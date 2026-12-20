using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VitoshaRouter.Infrastructure.Import;

public sealed class OpenMeteoElevationClient
{
    public const string EndpointUrl = "https://api.open-meteo.com/v1/elevation";
    public const int MaxBatchSize = 100;

    private const int CheckpointEveryBatches = 25;

    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(4)
    ];

    private static readonly TimeSpan DefaultBatchDelay = TimeSpan.FromMilliseconds(200);

    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(60);

    private readonly HttpClient _httpClient;
    private readonly string? _cachePath;
    private readonly TimeSpan _batchDelay;
    private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;

    public OpenMeteoElevationClient(
        HttpClient httpClient,
        string? cachePath = null,
        TimeSpan? batchDelay = null,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null)
    {
        _httpClient = httpClient;
        _cachePath = cachePath;
        _batchDelay = batchDelay ?? DefaultBatchDelay;
        _delayAsync = delayAsync ?? Task.Delay;
    }

    public async Task<Dictionary<long, double>> GetElevationsAsync(
        IReadOnlyDictionary<long, (double Latitude, double Longitude)> vertices,
        CancellationToken ct = default)
    {
        if (vertices.Count == 0)
        {
            return [];
        }

        Dictionary<long, double> cache = await LoadCacheAsync(ct);
        var result = new Dictionary<long, double>(vertices.Count);
        var missing = new List<(long Key, double Lat, double Lon)>();

        foreach (var (key, coord) in vertices.OrderBy(kv => kv.Key))
        {
            if (cache.TryGetValue(key, out double cachedElevation))
            {
                result[key] = cachedElevation;
            }
            else
            {
                missing.Add((key, coord.Latitude, coord.Longitude));
            }
        }

        if (missing.Count == 0)
        {
            return result;
        }

        bool cacheDirty = false;
        int batchesFetched = 0;

        try
        {
            for (int offset = 0; offset < missing.Count; offset += MaxBatchSize)
            {
                if (batchesFetched > 0 && _batchDelay > TimeSpan.Zero)
                {
                    await _delayAsync(_batchDelay, ct);
                }

                int count = Math.Min(MaxBatchSize, missing.Count - offset);
                var batch = missing.GetRange(offset, count);

                double[] elevations = await FetchBatchWithRetryAsync(batch, ct);

                for (int i = 0; i < batch.Count; i++)
                {
                    long key = batch[i].Key;
                    double elevation = elevations[i];
                    result[key] = elevation;
                    cache[key] = elevation;
                }

                cacheDirty = true;
                batchesFetched++;

                if (!string.IsNullOrWhiteSpace(_cachePath) && batchesFetched % CheckpointEveryBatches == 0)
                {
                    await SaveCacheAsync(cache, ct);
                }
            }
        }
        finally
        {
            if (cacheDirty && !string.IsNullOrWhiteSpace(_cachePath))
            {
                await SaveCacheAsync(cache, CancellationToken.None);
            }
        }

        return result;
    }

    private async Task<double[]> FetchBatchWithRetryAsync(
        IReadOnlyList<(long Key, double Lat, double Lon)> batch,
        CancellationToken ct)
    {
        string latitudes = string.Join(",", batch.Select(p => p.Lat.ToString("F7", CultureInfo.InvariantCulture)));
        string longitudes = string.Join(",", batch.Select(p => p.Lon.ToString("F7", CultureInfo.InvariantCulture)));
        string requestUrl = $"{EndpointUrl}?latitude={latitudes}&longitude={longitudes}";

        for (int attempt = 0; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                response = await _httpClient.GetAsync(requestUrl, ct);
            }
            catch (Exception ex) when (attempt < RetryDelays.Length &&
                                       !ct.IsCancellationRequested &&
                                       ex is HttpRequestException or TaskCanceledException)
            {
                await _delayAsync(RetryDelays[attempt], ct);
                continue;
            }

            TimeSpan retryDelay;
            using (response)
            {
                if (response.IsSuccessStatusCode)
                {
                    return await ReadElevationsAsync(response, batch.Count, ct);
                }

                bool isTransient = response.StatusCode == HttpStatusCode.TooManyRequests ||
                                   (int)response.StatusCode >= 500;

                if (!isTransient || attempt >= RetryDelays.Length)
                {
                    response.EnsureSuccessStatusCode();
                }

                retryDelay = GetRetryDelay(response, attempt);

                if (retryDelay > MaxRetryDelay)
                {
                    response.EnsureSuccessStatusCode();
                }
            }

            await _delayAsync(retryDelay, ct);
        }
    }

    private static async Task<double[]> ReadElevationsAsync(
        HttpResponseMessage response,
        int expectedCount,
        CancellationToken ct)
    {
        await using Stream stream = await response.Content.ReadAsStreamAsync(ct);
        OpenMeteoElevationResponse? payload =
            await JsonSerializer.DeserializeAsync<OpenMeteoElevationResponse>(stream, cancellationToken: ct);

        if (payload?.Elevation is null || payload.Elevation.Length != expectedCount)
        {
            throw new InvalidDataException(
                $"Open-Meteo returned {payload?.Elevation?.Length ?? 0} elevations for a batch of {expectedCount} coordinates.");
        }

        var parsed = new double[expectedCount];
        for (int i = 0; i < expectedCount; i++)
        {
            double value = payload.Elevation[i]
                ?? throw new InvalidDataException($"Open-Meteo returned null elevation at batch index {i}.");

            if (!double.IsFinite(value))
            {
                throw new InvalidDataException($"Open-Meteo returned non-finite elevation at batch index {i}.");
            }

            parsed[i] = value;
        }

        return parsed;
    }

    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
    {
        if (response.Headers.RetryAfter?.Delta is TimeSpan delta && delta > TimeSpan.Zero)
        {
            return delta;
        }

        return RetryDelays[attempt];
    }

    private async Task<Dictionary<long, double>> LoadCacheAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_cachePath) || !File.Exists(_cachePath))
        {
            return [];
        }

        await using FileStream stream = File.OpenRead(_cachePath);
        return await JsonSerializer.DeserializeAsync<Dictionary<long, double>>(stream, cancellationToken: ct) ?? [];
    }

    private async Task SaveCacheAsync(Dictionary<long, double> cache, CancellationToken ct)
    {
        string? directory = Path.GetDirectoryName(_cachePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = $"{_cachePath}.tmp";
        await using (FileStream stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, cache, cancellationToken: ct);
        }

        File.Move(tempPath, _cachePath!, overwrite: true);
    }

    private sealed record OpenMeteoElevationResponse(
        [property: JsonPropertyName("elevation")] double?[]? Elevation);
}

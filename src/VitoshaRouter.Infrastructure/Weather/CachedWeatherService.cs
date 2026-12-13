using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VitoshaRouter.Application.Interfaces;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Infrastructure.Weather;

public sealed class CachedWeatherService(
    HttpClient client,
    SqliteWeatherCache cache,
    IOptions<WeatherOptions> options,
    TimeProvider clock,
    ILogger<CachedWeatherService> logger) : IWeatherService
{
    public async Task<WeatherData> GetCurrentWeatherAsync(
        double latitude, double longitude, double elevationMeters, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var now = clock.GetUtcNow();
        var (zone, representativeElevation) = elevationMeters switch
        {
            < 1400 => ("VITOSHA_LOW", 1100),
            <= 1800 => ("VITOSHA_MID", 1600),
            _ => ("VITOSHA_RIDGE", 2100)
        };

        (WeatherData Data, DateTimeOffset FetchedAtUtc)? cached = null;
        try
        {
            cached = await cache.ReadAsync(zone, ct);
        }
        catch (Exception error) when (IsCacheError(error))
        {
            logger.LogWarning(error, "Could not read weather cache for {Zone}.", zone);
        }

        if (cached is { } fresh && now - fresh.FetchedAtUtc < TimeSpan.FromMinutes(options.Value.CacheTtlMinutes))
        {
            return fresh.Data;
        }

        WeatherData weather;
        try
        {
            weather = await FetchForecastAsync(latitude, longitude, representativeElevation, now, ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested &&
            error is HttpRequestException or OperationCanceledException or JsonException or InvalidDataException)
        {
            logger.LogWarning(error, "Open-Meteo forecast unavailable for {Zone}.", zone);
            if (cached is { } previous)
            {
                return previous.Data with
                {
                    IsFromFallbackCache = true,
                    SourceWarning = "Open-Meteo е недостъпен. Използва се последната запазена прогноза."
                };
            }

            return GetSeasonalFallback(representativeElevation, now.Month);
        }

        try
        {
            await cache.WriteAsync(zone, weather, now, ct);
        }
        catch (Exception error) when (IsCacheError(error))
        {
            logger.LogWarning(error, "Could not save weather cache for {Zone}.", zone);
        }

        return weather;
    }

    private async Task<WeatherData> FetchForecastAsync(
        double latitude, double longitude, int elevation, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var location = FormattableString.Invariant($"latitude={latitude}&longitude={longitude}&elevation={elevation}");
        var requestUri = $"forecast?{location}&hourly=precipitation,wind_speed_10m,temperature_2m"
            + "&wind_speed_unit=ms&temperature_unit=celsius&precipitation_unit=mm"
            + "&timeformat=unixtime&timezone=UTC&past_hours=1&forecast_hours=1";
        var forecast = await client.GetFromJsonAsync<ForecastResponse>(requestUri, cancellationToken);
        var hourly = forecast?.Hourly;
        if (hourly?.Time is null || hourly.Precipitation is null || hourly.WindSpeed is null || hourly.Temperature is null)
        {
            throw new InvalidDataException("Open-Meteo did not return all hourly weather series.");
        }

        var unixTime = now.ToUnixTimeSeconds();
        var index = Array.FindLastIndex(hourly.Time, time => time <= unixTime);
        if (index < 0 || index >= hourly.Precipitation.Length || index >= hourly.WindSpeed.Length ||
            index >= hourly.Temperature.Length || hourly.Precipitation[index] is not double precipitation ||
            hourly.WindSpeed[index] is not double windSpeed || hourly.Temperature[index] is not double temperature ||
            !double.IsFinite(precipitation) || !double.IsFinite(windSpeed) || !double.IsFinite(temperature) ||
            precipitation < 0 || windSpeed < 0)
        {
            throw new InvalidDataException("Open-Meteo did not return a valid current hourly observation.");
        }

        return new WeatherData(precipitation, windSpeed, temperature, false);
    }

    private static WeatherData GetSeasonalFallback(int elevation, int month)
    {
        var (precipitation, windSpeed, temperature) = month switch
        {
            12 or 1 or 2 => (1.0, 8.0, -2.0),
            3 or 4 or 5 => (1.0, 6.0, 8.0),
            6 or 7 or 8 => (0.5, 5.0, 17.0),
            _ => (1.0, 6.0, 7.0)
        };
        var elevationSteps = (elevation - 1100) / 500;
        return new WeatherData(
            precipitation, windSpeed + 2 * elevationSteps, temperature - 3 * elevationSteps,
            true, "Open-Meteo е недостъпен. Използват се ориентировъчни сезонни стойности.");
    }

    private static bool IsCacheError(Exception error) =>
        error is SqliteException or IOException or UnauthorizedAccessException or FormatException;

    private sealed record ForecastResponse(HourlyForecast? Hourly);

    private sealed record HourlyForecast(
        long[]? Time,
        double?[]? Precipitation,
        [property: JsonPropertyName("wind_speed_10m")] double?[]? WindSpeed,
        [property: JsonPropertyName("temperature_2m")] double?[]? Temperature);
}

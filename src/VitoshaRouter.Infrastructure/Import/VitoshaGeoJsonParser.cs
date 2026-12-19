using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using VitoshaRouter.Domain;

namespace VitoshaRouter.Infrastructure.Import;

public sealed record RawEdgeSegment(
    long FromKey,
    long ToKey,
    double LengthMeters,
    string? Highway,
    string? Surface,
    string? SacScale,
    string? TrackType);

public sealed record RawPoiRecord(
    string OsmId,
    string Name,
    string Category,
    double Latitude,
    double Longitude,
    double? OsmElevationMeters);

public sealed record ExtractedGeoData(
    Dictionary<long, (double Latitude, double Longitude)> Vertices,
    List<RawEdgeSegment> Segments,
    List<RawPoiRecord> Pois);

public sealed class VitoshaGeoJsonParser
{
    public const double MaxSegmentLengthMeters = 100.0;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static long PackCoordinateKey(double latitude, double longitude)
    {
        long latScaled = (long)Math.Round((latitude + 90.0) * 10_000_000.0, MidpointRounding.AwayFromZero);
        long lonScaled = (long)Math.Round((longitude + 180.0) * 10_000_000.0, MidpointRounding.AwayFromZero);
        return latScaled * 4_000_000_000L + lonScaled;
    }

    public async Task<ExtractedGeoData> ParseAsync(
        string geoJsonPath,
        string? exclusionsPath = null,
        string? trailheadsPath = null,
        CancellationToken ct = default)
    {
        HashSet<string> excludedIds = await LoadExcludedIdsAsync(exclusionsPath, ct);
        List<RawPoiRecord> trailheads = await LoadTrailheadsAsync(trailheadsPath, ct);

        await using FileStream stream = File.OpenRead(geoJsonPath);
        return await ParseStreamAsync(stream, excludedIds, trailheads, ct);
    }

    public async Task<ExtractedGeoData> ParseStreamAsync(
        Stream geoJsonStream,
        IReadOnlySet<string>? excludedIds = null,
        IReadOnlyList<RawPoiRecord>? extraPois = null,
        CancellationToken ct = default)
    {
        using JsonDocument doc = await JsonDocument.ParseAsync(geoJsonStream, cancellationToken: ct);
        JsonElement features = doc.RootElement.GetProperty("features");

        var rawWays = new List<(
            List<(double Lat, double Lon)> Coords,
            string? Highway,
            string? Surface,
            string? SacScale,
            string? TrackType)>();
        var vertexWayCounts = new Dictionary<long, int>();
        var pois = new List<RawPoiRecord>();

        foreach (JsonElement feature in features.EnumerateArray())
        {
            if (!feature.TryGetProperty("geometry", out JsonElement geometry) ||
                !feature.TryGetProperty("properties", out JsonElement props))
            {
                continue;
            }

            string geomType = GetStringProp(geometry, "type") ?? string.Empty;

            if (geomType == "LineString")
            {
                var coords = new List<(double Lat, double Lon)>();
                var seenInWay = new HashSet<long>();

                foreach (JsonElement pt in geometry.GetProperty("coordinates").EnumerateArray())
                {
                    double lon = pt[0].GetDouble();
                    double lat = pt[1].GetDouble();
                    coords.Add((lat, lon));

                    long key = PackCoordinateKey(lat, lon);
                    if (seenInWay.Add(key))
                    {
                        vertexWayCounts[key] = vertexWayCounts.GetValueOrDefault(key) + 1;
                    }
                }

                if (coords.Count >= 2)
                {
                    rawWays.Add((
                        coords,
                        GetStringProp(props, "highway"),
                        GetStringProp(props, "surface"),
                        GetStringProp(props, "sac_scale"),
                        GetStringProp(props, "tracktype")));
                }
            }
            else if (geomType == "Point")
            {
                string osmId = GetStringProp(props, "@id") ?? GetStringProp(feature, "id") ?? string.Empty;
                if (excludedIds is not null && excludedIds.Contains(osmId))
                {
                    continue;
                }

                RawPoiRecord? poi = TryParsePoi(osmId, props, geometry.GetProperty("coordinates"));
                if (poi is not null)
                {
                    pois.Add(poi);
                }
            }
        }

        var sharedJunctions = vertexWayCounts
            .Where(kv => kv.Value >= 2)
            .Select(kv => kv.Key)
            .ToHashSet();

        var vertices = new Dictionary<long, (double Lat, double Lon)>();
        var segments = new List<RawEdgeSegment>();

        foreach (var way in rawWays)
        {
            foreach (var seg in ResampleWay(way.Coords, sharedJunctions))
            {
                vertices.TryAdd(seg.FromKey, (seg.FromLat, seg.FromLon));
                vertices.TryAdd(seg.ToKey, (seg.ToLat, seg.ToLon));

                segments.Add(new RawEdgeSegment(
                    seg.FromKey,
                    seg.ToKey,
                    seg.ArcLengthMeters,
                    way.Highway,
                    way.Surface,
                    way.SacScale,
                    way.TrackType));
            }
        }

        if (extraPois is not null)
        {
            pois.AddRange(extraPois);
        }

        return new ExtractedGeoData(vertices, segments, pois);
    }

    private static IEnumerable<(
        long FromKey, double FromLat, double FromLon,
        long ToKey, double ToLat, double ToLon,
        double ArcLengthMeters)> ResampleWay(
        IReadOnlyList<(double Lat, double Lon)> coords,
        HashSet<long> sharedJunctions)
    {
        var subChains = new List<List<(double Lat, double Lon)>>();
        var current = new List<(double Lat, double Lon)> { coords[0] };

        for (int i = 1; i < coords.Count; i++)
        {
            current.Add(coords[i]);
            long key = PackCoordinateKey(coords[i].Lat, coords[i].Lon);

            if (i < coords.Count - 1 && sharedJunctions.Contains(key))
            {
                subChains.Add(current);
                current = new List<(double Lat, double Lon)> { coords[i] };
            }
        }
        subChains.Add(current);

        foreach (var chain in subChains)
        {
            var cumulative = new double[chain.Count];
            for (int i = 1; i < chain.Count; i++)
            {
                cumulative[i] = cumulative[i - 1] + RouteEvaluator.CalculateHaversineDistance(
                    chain[i - 1].Lat, chain[i - 1].Lon, chain[i].Lat, chain[i].Lon);
            }

            double totalLength = cumulative[^1];
            if (totalLength <= 0.01)
            {
                continue;
            }

            int segmentCount = Math.Max(1, (int)Math.Ceiling(totalLength / MaxSegmentLengthMeters));
            double stepLength = totalLength / segmentCount;

            var sampledPoints = new List<(double Lat, double Lon)>(segmentCount + 1) { chain[0] };

            int segIdx = 0;
            for (int s = 1; s < segmentCount; s++)
            {
                double target = stepLength * s;
                while (segIdx < cumulative.Length - 2 && cumulative[segIdx + 1] < target)
                {
                    segIdx++;
                }

                double span = cumulative[segIdx + 1] - cumulative[segIdx];
                double t = span > 0 ? (target - cumulative[segIdx]) / span : 0.0;

                double lat = chain[segIdx].Lat + t * (chain[segIdx + 1].Lat - chain[segIdx].Lat);
                double lon = chain[segIdx].Lon + t * (chain[segIdx + 1].Lon - chain[segIdx].Lon);
                sampledPoints.Add((lat, lon));
            }
            sampledPoints.Add(chain[^1]);

            for (int i = 0; i < sampledPoints.Count - 1; i++)
            {
                var p1 = sampledPoints[i];
                var p2 = sampledPoints[i + 1];
                long k1 = PackCoordinateKey(p1.Lat, p1.Lon);
                long k2 = PackCoordinateKey(p2.Lat, p2.Lon);
                if (k1 == k2)
                {
                    continue;
                }

                yield return (k1, p1.Lat, p1.Lon, k2, p2.Lat, p2.Lon, stepLength);
            }
        }
    }

    private static RawPoiRecord? TryParsePoi(string osmId, JsonElement props, JsonElement coords)
    {
        string? rawName = GetStringProp(props, "name");
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return null;
        }

        string cleanName = NormalizePoiName(rawName);
        if (string.IsNullOrWhiteSpace(cleanName))
        {
            return null;
        }

        string? category = ClassifyPoiCategory(props);
        if (category is null)
        {
            return null;
        }

        double lon = coords[0].GetDouble();
        double lat = coords[1].GetDouble();

        double? osmElevation = null;
        string? eleRaw = GetStringProp(props, "ele");
        if (!string.IsNullOrWhiteSpace(eleRaw) &&
            double.TryParse(
                eleRaw.Replace(',', '.'),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsedEle))
        {
            osmElevation = parsedEle;
        }

        return new RawPoiRecord(osmId, cleanName, category, lat, lon, osmElevation);
    }

    private static string NormalizePoiName(string rawName)
    {
        int semiIndex = rawName.IndexOf(';');
        string cleaned = semiIndex >= 0 ? rawName[..semiIndex] : rawName;
        return cleaned.Trim();
    }

    private static string? ClassifyPoiCategory(JsonElement props)
    {
        string? tourism = GetStringProp(props, "tourism");
        string? amenity = GetStringProp(props, "amenity");
        string? natural = GetStringProp(props, "natural");
        string? waterway = GetStringProp(props, "waterway");
        string? landuse = GetStringProp(props, "landuse");
        string? place = GetStringProp(props, "place");

        if (amenity == "shelter")
        {
            return "shelter";
        }

        if (tourism is "alpine_hut" or "wilderness_hut")
        {
            return "hut";
        }

        if (natural == "peak")
        {
            return "peak";
        }

        if (amenity == "drinking_water" || natural == "spring")
        {
            return "fountain";
        }

        if (tourism is "viewpoint" or "attraction" or "museum" or "picnic_site" ||
            waterway == "waterfall" ||
            natural is "scree" or "rock" or "water" or "grassland" ||
            landuse == "meadow" ||
            amenity is "place_of_worship" or "monastery" ||
            place is "locality" or "village")
        {
            return "landmark";
        }

        return null;
    }

    private static string? GetStringProp(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement val) && val.ValueKind == JsonValueKind.String
            ? val.GetString()
            : null;

    private static async Task<HashSet<string>> LoadExcludedIdsAsync(string? path, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        await using FileStream stream = File.OpenRead(path);
        var entries = await JsonSerializer.DeserializeAsync<List<PoiExclusionEntry>>(stream, JsonOptions, ct);
        return entries?.Select(e => e.OsmId).ToHashSet(StringComparer.OrdinalIgnoreCase)
               ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    private static async Task<List<RawPoiRecord>> LoadTrailheadsAsync(string? path, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return [];
        }

        await using FileStream stream = File.OpenRead(path);
        var entries = await JsonSerializer.DeserializeAsync<List<TrailheadEntry>>(stream, JsonOptions, ct) ?? [];
        return entries.Select((t, idx) => new RawPoiRecord(
            $"trailhead/{idx + 1}", t.Name, t.Category, t.Latitude, t.Longitude, null)).ToList();
    }

    private sealed record PoiExclusionEntry(
        [property: JsonPropertyName("osmId")] string OsmId,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("reason")] string Reason);

    private sealed record TrailheadEntry(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("category")] string Category,
        [property: JsonPropertyName("latitude")] double Latitude,
        [property: JsonPropertyName("longitude")] double Longitude);
}

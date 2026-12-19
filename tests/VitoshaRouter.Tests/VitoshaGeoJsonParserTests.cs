using System.Text;
using VitoshaRouter.Domain;
using VitoshaRouter.Infrastructure.Import;

namespace VitoshaRouter.Tests;

public class VitoshaGeoJsonParserTests
{
    private readonly VitoshaGeoJsonParser _parser = new();

    [Fact]
    public async Task ResamplesLongPolylineIntoSegmentsAtMost100MetersAndPreservesLength()
    {
        // ~250 m straight north-south trail
        const string geoJson = """
        {
          "type": "FeatureCollection",
          "features": [
            {
              "type": "Feature",
              "id": "way/1",
              "properties": { "@id": "way/1", "highway": "path", "surface": "ground" },
              "geometry": {
                "type": "LineString",
                "coordinates": [
                  [23.2800000, 42.5800000],
                  [23.2800000, 42.5822500]
                ]
              }
            }
          ]
        }
        """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(geoJson));
        ExtractedGeoData data = await _parser.ParseStreamAsync(stream);

        double expectedLength = RouteEvaluator.CalculateHaversineDistance(42.58, 23.28, 42.58225, 23.28);

        Assert.Equal(3, data.Segments.Count);
        Assert.All(data.Segments, s => Assert.InRange(s.LengthMeters, 1.0, VitoshaGeoJsonParser.MaxSegmentLengthMeters));
        Assert.Equal(expectedLength, data.Segments.Sum(s => s.LengthMeters), precision: 2);
    }

    [Fact]
    public async Task PreservesSharedJunctionVertexBetweenIntersectingWays()
    {
        // Two ways intersecting at (42.5805, 23.2800) inside a ~111 m way
        const string geoJson = """
        {
          "type": "FeatureCollection",
          "features": [
            {
              "type": "Feature",
              "id": "way/1",
              "properties": { "@id": "way/1", "highway": "path" },
              "geometry": {
                "type": "LineString",
                "coordinates": [
                  [23.2800000, 42.5800000],
                  [23.2800000, 42.5805000],
                  [23.2800000, 42.5810000]
                ]
              }
            },
            {
              "type": "Feature",
              "id": "way/2",
              "properties": { "@id": "way/2", "highway": "track" },
              "geometry": {
                "type": "LineString",
                "coordinates": [
                  [23.2800000, 42.5805000],
                  [23.2806000, 42.5805000]
                ]
              }
            }
          ]
        }
        """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(geoJson));
        ExtractedGeoData data = await _parser.ParseStreamAsync(stream);

        long junctionKey = VitoshaGeoJsonParser.PackCoordinateKey(42.5805, 23.2800);
        Assert.True(data.Vertices.ContainsKey(junctionKey));
        Assert.Equal(3, data.Segments.Count);
    }

    [Fact]
    public async Task FiltersExcludedAndUnnamedPoisAndNormalizesNamesAndCategories()
    {
        const string geoJson = """
        {
          "type": "FeatureCollection",
          "features": [
            {
              "type": "Feature",
              "id": "node/1",
              "properties": { "@id": "node/1", "natural": "peak", "name": "Голям Резен;TT16A", "ele": "2277" },
              "geometry": { "type": "Point", "coordinates": [23.2900, 42.5648] }
            },
            {
              "type": "Feature",
              "id": "way/2",
              "properties": { "@id": "way/2", "tourism": "alpine_hut", "name": "Заслон Кикиш" },
              "geometry": { "type": "Point", "coordinates": [23.2826, 42.6190] }
            },
            {
              "type": "Feature",
              "id": "node/3",
              "properties": { "@id": "node/3", "amenity": "shelter", "name": "Самара" },
              "geometry": { "type": "Point", "coordinates": [23.2470, 42.5800] }
            },
            {
              "type": "Feature",
              "id": "way/4",
              "properties": { "@id": "way/4", "tourism": "alpine_hut", "name": "х. Есперанто" },
              "geometry": { "type": "Point", "coordinates": [23.2500, 42.6100] }
            },
            {
              "type": "Feature",
              "id": "node/5",
              "properties": { "@id": "node/5", "amenity": "drinking_water" },
              "geometry": { "type": "Point", "coordinates": [23.2600, 42.6050] }
            }
          ]
        }
        """;

        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "way/4" };

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(geoJson));
        ExtractedGeoData data = await _parser.ParseStreamAsync(stream, excluded);

        Assert.Equal(3, data.Pois.Count);

        RawPoiRecord peak = Assert.Single(data.Pois, p => p.OsmId == "node/1");
        Assert.Equal("Голям Резен", peak.Name);
        Assert.Equal("peak", peak.Category);
        Assert.Equal(2277.0, peak.OsmElevationMeters);

        RawPoiRecord hut = Assert.Single(data.Pois, p => p.OsmId == "way/2");
        Assert.Equal("hut", hut.Category);

        RawPoiRecord shelter = Assert.Single(data.Pois, p => p.OsmId == "node/3");
        Assert.Equal("shelter", shelter.Category);
    }

    [Fact]
    public async Task ParsesRealVitoshaGeoJsonWithExclusionsAndTrailheads()
    {
        string dataDir = FindRepoDataDirectory();
        ExtractedGeoData data = await _parser.ParseAsync(
            Path.Combine(dataDir, "vitosha-osm.geojson"),
            Path.Combine(dataDir, "poi-exclusions.json"),
            Path.Combine(dataDir, "trailheads.json"));

        Assert.True(data.Vertices.Count > 5_000);
        Assert.All(data.Segments, s => Assert.True(s.LengthMeters <= VitoshaGeoJsonParser.MaxSegmentLengthMeters + 0.01));
        Assert.True(data.Pois.Count >= 100);

        Assert.DoesNotContain(data.Pois, p => p.OsmId == "way/56057967");
        Assert.DoesNotContain(data.Pois, p => p.Name.Contains(";TT", StringComparison.OrdinalIgnoreCase));

        Assert.Contains(data.Pois, p => p.Name == "кв. Бояна");
        Assert.Contains(data.Pois, p => p.Name == "кв. Княжево");
        Assert.Contains(data.Pois, p => p.Category == "hut");
        Assert.Contains(data.Pois, p => p.Category == "peak");
        Assert.Contains(data.Pois, p => p.Category == "shelter");
        Assert.Contains(data.Pois, p => p.Category == "fountain");
        Assert.Contains(data.Pois, p => p.Category == "landmark");
    }

    private static string FindRepoDataDirectory()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "data", "vitosha-osm.geojson");
            if (File.Exists(candidate))
            {
                return Path.Combine(dir.FullName, "data");
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository data/vitosha-osm.geojson.");
    }
}

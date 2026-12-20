using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VitoshaRouter.Domain.Models;
using VitoshaRouter.Infrastructure.Data;
using VitoshaRouter.Infrastructure.Import;

namespace VitoshaRouter.Tests;

public class GraphTopologyTests
{
    [Fact]
    public void TarjanSccExtractsLargestComponentAndCompactsNodeAndEdgeIds()
    {
        var nodes = new List<Node>
        {
            new() { Id = 10, OsmId = 10, Latitude = 42.580, Longitude = 23.290, ElevationMeters = 1800 },
            new() { Id = 20, OsmId = 20, Latitude = 42.581, Longitude = 23.290, ElevationMeters = 1810 },
            new() { Id = 30, OsmId = 30, Latitude = 42.582, Longitude = 23.290, ElevationMeters = 1820 },
            new() { Id = 40, OsmId = 40, Latitude = 42.590, Longitude = 23.300, ElevationMeters = 1600 },
            new() { Id = 50, OsmId = 50, Latitude = 42.591, Longitude = 23.300, ElevationMeters = 1610 }
        };

        var edges = new List<Edge>
        {
            new() { Id = 1, FromNodeId = 10, ToNodeId = 20, LengthMeters = 50 },
            new() { Id = 2, FromNodeId = 20, ToNodeId = 30, LengthMeters = 50 },
            new() { Id = 3, FromNodeId = 30, ToNodeId = 10, LengthMeters = 50 },
            new() { Id = 4, FromNodeId = 30, ToNodeId = 40, LengthMeters = 80 },
            new() { Id = 5, FromNodeId = 40, ToNodeId = 50, LengthMeters = 50 },
            new() { Id = 6, FromNodeId = 50, ToNodeId = 40, LengthMeters = 50 }
        };

        var (sccNodes, sccEdges) = TarjanSccFilter.ExtractLargestComponent(nodes, edges);

        Assert.Equal(3, sccNodes.Count);
        Assert.Equal([1, 2, 3], sccNodes.Select(n => n.Id).ToArray());
        Assert.Equal([10L, 20L, 30L], sccNodes.Select(n => n.OsmId).ToArray());

        Assert.Equal(3, sccEdges.Count);
        Assert.Equal([1, 2, 3], sccEdges.Select(e => e.Id).ToArray());
        Assert.All(sccEdges, e =>
        {
            Assert.InRange(e.FromNodeId, 1, 3);
            Assert.InRange(e.ToNodeId, 1, 3);
        });
    }

    [Fact]
    public void TarjanSccHandlesDeepChainIteratively()
    {
        const int count = 5_000;
        var nodes = Enumerable.Range(1, count)
            .Select(i => new Node { Id = i, OsmId = i, Latitude = 42.5 + i * 0.00001, Longitude = 23.25, ElevationMeters = 1500 })
            .ToList();

        var edges = new List<Edge>((count - 1) * 2);
        int edgeId = 1;
        for (int i = 1; i < count; i++)
        {
            edges.Add(new Edge { Id = edgeId++, FromNodeId = i, ToNodeId = i + 1, LengthMeters = 20 });
            edges.Add(new Edge { Id = edgeId++, FromNodeId = i + 1, ToNodeId = i, LengthMeters = 20 });
        }

        var (sccNodes, sccEdges) = TarjanSccFilter.ExtractLargestComponent(nodes, edges);

        Assert.Equal(count, sccNodes.Count);
        Assert.Equal((count - 1) * 2, sccEdges.Count);
    }

    [Fact]
    public void PoiSnapperSnapsWithin100MetersDropsDistantAndFallsBackToNodeElevation()
    {
        var sccNodes = new List<Node>
        {
            new() { Id = 1, OsmId = 1, Latitude = 42.56310, Longitude = 23.27930, ElevationMeters = 2285.0 },
            new() { Id = 2, OsmId = 2, Latitude = 42.58290, Longitude = 23.29210, ElevationMeters = 1810.5 }
        };

        var rawPois = new List<RawPoiRecord>
        {
            new("node/1", "Черни връх", "peak", 42.56325, 23.27930, 2290.0),
            new("way/2", "Хижа Алеко", "hut", 42.58320, 23.29210, null),
            new("way/3", "Далечен обект", "landmark", 42.59000, 23.29210, null)
        };

        PoiSnapResult result = PoiSnapper.Snap(rawPois, sccNodes);

        Assert.Equal(2, result.SnappedPois.Count);
        Assert.Equal(1, result.DroppedTooFarCount);
        Assert.Equal(0, result.DeduplicatedCount);

        PointOfInterest peak = Assert.Single(result.SnappedPois, p => p.Name == "Черни връх");
        Assert.Equal(1, peak.NearestNodeId);
        Assert.Equal(2290.0, peak.ElevationMeters);

        PointOfInterest hut = Assert.Single(result.SnappedPois, p => p.Name == "Хижа Алеко");
        Assert.Equal(2, hut.NearestNodeId);
        Assert.Equal(1810.5, hut.ElevationMeters);
    }

    [Fact]
    public void PoiSnapperDeduplicatesNearbySameNameButPreservesDistantSameName()
    {
        var sccNodes = new List<Node>
        {
            new() { Id = 1, OsmId = 1, Latitude = 42.63650, Longitude = 23.24390, ElevationMeters = 1345.0 },
            new() { Id = 2, OsmId = 2, Latitude = 42.54000, Longitude = 23.26000, ElevationMeters = 1869.0 },
            new() { Id = 3, OsmId = 3, Latitude = 42.59000, Longitude = 23.22000, ElevationMeters = 1520.0 }
        };

        var rawPois = new List<RawPoiRecord>
        {
            new("node/10", "Копитото", "landmark", 42.63655, 23.24390, null),
            new("node/11", "Копитото", "peak", 42.63658, 23.24392, 1348.0),
            new("node/274078190", "Черната скала", "peak", 42.54005, 23.26000, 1869.0),
            new("node/3960078236", "Черната скала", "landmark", 42.59005, 23.22000, null)
        };

        PoiSnapResult result = PoiSnapper.Snap(rawPois, sccNodes);

        Assert.Equal(3, result.SnappedPois.Count);
        Assert.Equal(0, result.DroppedTooFarCount);
        Assert.Equal(1, result.DeduplicatedCount);

        PointOfInterest kopitoto = Assert.Single(result.SnappedPois, p => p.Name == "Копитото");
        Assert.Equal(1348.0, kopitoto.ElevationMeters);
        Assert.Equal("peak", kopitoto.Category);

        Assert.Equal(2, result.SnappedPois.Count(p => p.Name == "Черната скала"));
    }

    [Fact]
    public void ElevationSmootherReducesDemStaircaseSpikeAndPreservesSymmetry()
    {
        var nodes = new List<Node>
        {
            new() { Id = 1, OsmId = 1, Latitude = 42.5800, Longitude = 23.2900, ElevationMeters = 1500.0 },
            new() { Id = 2, OsmId = 2, Latitude = 42.5804, Longitude = 23.2900, ElevationMeters = 1500.0 },
            new() { Id = 3, OsmId = 3, Latitude = 42.5805, Longitude = 23.2900, ElevationMeters = 1530.0 },
            new() { Id = 4, OsmId = 4, Latitude = 42.5809, Longitude = 23.2900, ElevationMeters = 1530.0 }
        };

        var edges = new List<Edge>
        {
            new() { Id = 1, FromNodeId = 1, ToNodeId = 2, LengthMeters = 50.0, ElevationDeltaMeters = 0.0, Slope = 0.0, TrailClass = TrailClass.ForestPathBelow1800m },
            new() { Id = 2, FromNodeId = 2, ToNodeId = 1, LengthMeters = 50.0, ElevationDeltaMeters = 0.0, Slope = 0.0, TrailClass = TrailClass.ForestPathBelow1800m },
            new() { Id = 3, FromNodeId = 2, ToNodeId = 3, LengthMeters = 10.0, ElevationDeltaMeters = 30.0, Slope = 3.0, TrailClass = TrailClass.ForestPathBelow1800m },
            new() { Id = 4, FromNodeId = 3, ToNodeId = 2, LengthMeters = 10.0, ElevationDeltaMeters = -30.0, Slope = -3.0, TrailClass = TrailClass.ForestPathBelow1800m },
            new() { Id = 5, FromNodeId = 3, ToNodeId = 4, LengthMeters = 50.0, ElevationDeltaMeters = 0.0, Slope = 0.0, TrailClass = TrailClass.ForestPathBelow1800m },
            new() { Id = 6, FromNodeId = 4, ToNodeId = 3, LengthMeters = 50.0, ElevationDeltaMeters = 0.0, Slope = 0.0, TrailClass = TrailClass.ForestPathBelow1800m }
        };

        var (smoothedNodes, smoothedEdges) = ElevationSmoother.Smooth(nodes, edges);

        Assert.Equal(4, smoothedNodes.Count);
        Assert.Equal(6, smoothedEdges.Count);

        Edge stepUp = Assert.Single(smoothedEdges, e => e.FromNodeId == 2 && e.ToNodeId == 3);
        Edge stepDown = Assert.Single(smoothedEdges, e => e.FromNodeId == 3 && e.ToNodeId == 2);

        Assert.InRange(stepUp.Slope, 0.01, 0.5);
        Assert.Equal(-stepUp.ElevationDeltaMeters, stepDown.ElevationDeltaMeters);
        Assert.Equal(-stepUp.Slope, stepDown.Slope);
        Assert.True(smoothedNodes[0].ElevationMeters < smoothedNodes[1].ElevationMeters);
        Assert.True(smoothedNodes[1].ElevationMeters < smoothedNodes[2].ElevationMeters);
        Assert.True(smoothedNodes[2].ElevationMeters < smoothedNodes[3].ElevationMeters);
    }

    [Fact]
    public void ElevationSmootherPreservesFlatElevationsAndIsolatesDisconnectedComponents()
    {
        var nodes = new List<Node>
        {
            new() { Id = 1, OsmId = 1, Latitude = 42.5800, Longitude = 23.2900, ElevationMeters = 2000.0 },
            new() { Id = 2, OsmId = 2, Latitude = 42.5805, Longitude = 23.2900, ElevationMeters = 2000.0 },
            new() { Id = 3, OsmId = 3, Latitude = 42.5801, Longitude = 23.2901, ElevationMeters = 1000.0 },
            new() { Id = 4, OsmId = 4, Latitude = 42.5806, Longitude = 23.2901, ElevationMeters = 1000.0 }
        };

        var edges = new List<Edge>
        {
            new() { Id = 1, FromNodeId = 1, ToNodeId = 2, LengthMeters = 50.0, TrailClass = TrailClass.RockyOrRidgeAbove1800m, IsExposedRidge = true },
            new() { Id = 2, FromNodeId = 2, ToNodeId = 1, LengthMeters = 50.0, TrailClass = TrailClass.RockyOrRidgeAbove1800m, IsExposedRidge = true },
            new() { Id = 3, FromNodeId = 3, ToNodeId = 4, LengthMeters = 50.0, TrailClass = TrailClass.ForestPathBelow1800m },
            new() { Id = 4, FromNodeId = 4, ToNodeId = 3, LengthMeters = 50.0, TrailClass = TrailClass.ForestPathBelow1800m }
        };

        var (smoothedNodes, smoothedEdges) = ElevationSmoother.Smooth(nodes, edges);

        Assert.Equal(2000.0, smoothedNodes.Single(n => n.Id == 1).ElevationMeters);
        Assert.Equal(2000.0, smoothedNodes.Single(n => n.Id == 2).ElevationMeters);
        Assert.Equal(1000.0, smoothedNodes.Single(n => n.Id == 3).ElevationMeters);
        Assert.Equal(1000.0, smoothedNodes.Single(n => n.Id == 4).ElevationMeters);
        Assert.All(smoothedEdges, e => Assert.Equal(0.0, e.Slope));
    }

    [Fact]
    public async Task RunFullImportAsyncFiltersToSccSnapsPoisAndPersistsDatabase()
    {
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
                  [23.29000, 42.58000],
                  [23.29000, 42.58050]
                ]
              }
            },
            {
              "type": "Feature",
              "id": "way/2",
              "properties": { "@id": "way/2", "highway": "path", "surface": "ground" },
              "geometry": {
                "type": "LineString",
                "coordinates": [
                  [23.29000, 42.58050],
                  [23.29060, 42.58050]
                ]
              }
            },
            {
              "type": "Feature",
              "id": "way/3",
              "properties": { "@id": "way/3", "highway": "path" },
              "geometry": {
                "type": "LineString",
                "coordinates": [
                  [23.20000, 42.50000],
                  [23.20000, 42.50050]
                ]
              }
            },
            {
              "type": "Feature",
              "id": "node/100",
              "properties": { "@id": "node/100", "tourism": "alpine_hut", "name": "Хижа Алеко" },
              "geometry": { "type": "Point", "coordinates": [23.29010, 42.58005] }
            },
            {
              "type": "Feature",
              "id": "node/101",
              "properties": { "@id": "node/101", "natural": "peak", "name": "Изолиран връх" },
              "geometry": { "type": "Point", "coordinates": [23.20005, 42.50005] }
            }
          ]
        }
        """;

        string tempGeoJson = Path.Combine(Path.GetTempPath(), $"vitosha-import-{Guid.NewGuid():N}.geojson");
        await File.WriteAllTextAsync(tempGeoJson, geoJson, Encoding.UTF8);

        try
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();

            var options = new DbContextOptionsBuilder<VitoshaDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var db = new VitoshaDbContext(options);
            using var handler = new StubElevationHandler();
            using var httpClient = new HttpClient(handler);
            var elevationClient = new OpenMeteoElevationClient(httpClient, delayAsync: (_, _) => Task.CompletedTask);
            var importer = new VitoshaDataImporter(db, elevationClient);

            ImportSummary summary = await importer.RunFullImportAsync(tempGeoJson);

            Assert.Equal(5, summary.RawVertexCount);
            Assert.Equal(3, summary.SccNodeCount);
            Assert.Equal(4, summary.SccEdgeCount);
            Assert.Equal(1, summary.SnappedPoiCount);
            Assert.Equal(1, summary.DroppedPoiCount);

            Assert.Equal(3, await db.Nodes.CountAsync());
            Assert.Equal(4, await db.Edges.CountAsync());
            PointOfInterest savedPoi = Assert.Single(await db.PointsOfInterest.ToListAsync());
            Assert.Equal("Хижа Алеко", savedPoi.Name);
        }
        finally
        {
            if (File.Exists(tempGeoJson))
            {
                File.Delete(tempGeoJson);
            }
        }
    }

    private sealed class StubElevationHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string latPart = request.RequestUri!.Query.Split("latitude=")[1].Split('&')[0];
            int count = latPart.Split(',').Length;
            string elevations = string.Join(",", Enumerable.Repeat("1810.0", count));

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""{"elevation":[{{elevations}}]}""", Encoding.UTF8, "application/json")
            });
        }
    }
}

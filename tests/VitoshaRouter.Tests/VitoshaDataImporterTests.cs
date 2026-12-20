using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VitoshaRouter.Domain.Models;
using VitoshaRouter.Infrastructure.Data;
using VitoshaRouter.Infrastructure.Import;

namespace VitoshaRouter.Tests;

public class VitoshaDataImporterTests
{
    [Theory]
    [InlineData("path", "ground", "demanding_mountain_hiking", null, 1950, TrailClass.DemandingAlpine)]
    [InlineData("path", null, "alpine_hiking", null, 2100, TrailClass.DemandingAlpine)]
    [InlineData("path", "ground", "mountain_hiking", null, 1500, TrailClass.RockyOrRidgeAbove1800m)]
    [InlineData("path", "scree", null, null, 1400, TrailClass.RockyOrRidgeAbove1800m)]
    [InlineData("tertiary", "asphalt", null, null, 1850, TrailClass.TrackOrPaved)]
    [InlineData("path", "asphalt", null, null, 1200, TrailClass.TrackOrPaved)]
    [InlineData("track", "gravel", null, "grade2", 1300, TrailClass.TrackOrPaved)]
    [InlineData("track", null, null, "grade1", 1200, TrailClass.TrackOrPaved)]
    [InlineData("track", "ground", null, "grade4", 1300, TrailClass.ForestPathBelow1800m)]
    [InlineData("path", "dirt", null, null, 1450, TrailClass.ForestPathBelow1800m)]
    [InlineData("path", null, null, null, 1800, TrailClass.ForestPathBelow1800m)]
    [InlineData("path", null, null, null, 1801, TrailClass.RockyOrRidgeAbove1800m)]
    public void TrailClassMapperClassifiesOsmTagsAndElevation(
        string? highway,
        string? surface,
        string? sacScale,
        string? trackType,
        double meanElevationMeters,
        TrailClass expected)
    {
        TrailClass actual = TrailClassMapper.Classify(highway, surface, sacScale, trackType, meanElevationMeters);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(1200.0, false)]
    [InlineData(1800.0, false)]
    [InlineData(1800.1, true)]
    [InlineData(2290.0, true)]
    public void TrailClassMapperMarksExposedRidgeStrictlyAbove1800Meters(double meanElevationMeters, bool expected)
    {
        Assert.Equal(expected, TrailClassMapper.IsExposedRidge(meanElevationMeters));
    }

    [Fact]
    public async Task ElevationClientBatchesBy100RetriesTransientErrorsAndCachesToDisk()
    {
        int callCount = 0;
        var batchSizes = new List<int>();
        var recordedDelays = new List<TimeSpan>();

        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            callCount++;
            if (callCount == 1)
            {
                var rateLimited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                rateLimited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(3));
                return Task.FromResult(rateLimited);
            }

            if (callCount == 2)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }

            string query = request.RequestUri!.Query;
            string latParam = query.Split("latitude=")[1].Split('&')[0];
            int count = latParam.Split(',').Length;
            batchSizes.Add(count);

            int offset = batchSizes.Count == 1 ? 0 : 100;
            double[] elevations = Enumerable.Range(offset, count).Select(i => 1200.0 + i).ToArray();
            string json = JsonSerializer.Serialize(new { elevation = elevations });

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });

        using var httpClient = new HttpClient(handler);
        string cacheFile = Path.Combine(Path.GetTempPath(), $"vitosha-ele-cache-{Guid.NewGuid():N}.json");

        try
        {
            var vertices = Enumerable.Range(1, 105).ToDictionary(
                i => (long)i,
                i => (42.55 + i * 0.0001, 23.25 + i * 0.0001));

            var client = new OpenMeteoElevationClient(
                httpClient,
                cachePath: cacheFile,
                batchDelay: TimeSpan.FromMilliseconds(200),
                delayAsync: (delay, _) =>
                {
                    recordedDelays.Add(delay);
                    return Task.CompletedTask;
                });

            Dictionary<long, double> firstRun = await client.GetElevationsAsync(vertices);

            Assert.Equal(105, firstRun.Count);
            Assert.Equal(4, callCount);
            Assert.Equal([100, 5], batchSizes);
            Assert.Equal(
                [TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(200)],
                recordedDelays);
            Assert.Equal(1200.0, firstRun[1]);
            Assert.Equal(1304.0, firstRun[105]);
            Assert.True(File.Exists(cacheFile));

            Dictionary<long, double> secondRun = await client.GetElevationsAsync(vertices);

            Assert.Equal(4, callCount);
            Assert.Equal(firstRun, secondRun);
        }
        finally
        {
            if (File.Exists(cacheFile))
            {
                File.Delete(cacheFile);
            }
        }
    }

    [Fact]
    public async Task ElevationClientFailsFastOnBadRequest()
    {
        int callCount = 0;
        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            callCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
        });

        using var httpClient = new HttpClient(handler);
        var client = new OpenMeteoElevationClient(httpClient, delayAsync: (_, _) => Task.CompletedTask);

        var vertices = new Dictionary<long, (double, double)>
        {
            [1] = (42.58, 23.29)
        };

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetElevationsAsync(vertices));
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task ElevationClientFailsFastWhenRetryAfterExceedsCap()
    {
        int callCount = 0;
        var recordedDelays = new List<TimeSpan>();

        using var handler = new StubHttpMessageHandler((_, _) =>
        {
            callCount++;
            var rateLimited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            rateLimited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(30));
            return Task.FromResult(rateLimited);
        });

        using var httpClient = new HttpClient(handler);
        var client = new OpenMeteoElevationClient(
            httpClient,
            delayAsync: (delay, _) =>
            {
                recordedDelays.Add(delay);
                return Task.CompletedTask;
            });

        var vertices = new Dictionary<long, (double, double)>
        {
            [1] = (42.58, 23.29)
        };

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetElevationsAsync(vertices));
        Assert.Equal(1, callCount);
        Assert.Empty(recordedDelays);
    }

    [Fact]
    public async Task ImporterBuildsDirectedEdgesWithOppositeSlopesAndSavesToSqlite()
    {
        long keyA = VitoshaGeoJsonParser.PackCoordinateKey(42.5800, 23.2900);
        long keyB = VitoshaGeoJsonParser.PackCoordinateKey(42.5809, 23.2900);

        var extracted = new ExtractedGeoData(
            Vertices: new Dictionary<long, (double Latitude, double Longitude)>
            {
                [keyA] = (42.5800, 23.2900),
                [keyB] = (42.5809, 23.2900)
            },
            Segments:
            [
                new RawEdgeSegment(keyA, keyB, 100.0, "path", "ground", null, null)
            ],
            Pois: []);

        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VitoshaDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new VitoshaDbContext(options);
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"elevation":[1800.0,1820.0]}""", Encoding.UTF8, "application/json")
            }));
        using var httpClient = new HttpClient(handler);
        var elevationClient = new OpenMeteoElevationClient(httpClient, delayAsync: (_, _) => Task.CompletedTask);
        var importer = new VitoshaDataImporter(db, elevationClient);

        var (nodes, edges) = await importer.BuildElevatedGraphAsync(extracted);

        Assert.Equal(2, nodes.Count);
        Assert.Equal(2, edges.Count);

        Edge uphill = Assert.Single(edges, e => e.FromNodeId == 1 && e.ToNodeId == 2);
        Edge downhill = Assert.Single(edges, e => e.FromNodeId == 2 && e.ToNodeId == 1);

        Assert.Equal(100.0, uphill.LengthMeters);
        Assert.Equal(20.0, uphill.ElevationDeltaMeters);
        Assert.Equal(0.2, uphill.Slope, precision: 5);
        Assert.Equal(-20.0, downhill.ElevationDeltaMeters);
        Assert.Equal(-0.2, downhill.Slope, precision: 5);
        Assert.Equal(TrailClass.RockyOrRidgeAbove1800m, uphill.TrailClass);
        Assert.True(uphill.IsExposedRidge);

        var pois = new List<PointOfInterest>
        {
            new()
            {
                Id = 1,
                Name = "Хижа Алеко",
                Category = "hut",
                Latitude = 42.5800,
                Longitude = 23.2900,
                ElevationMeters = 1800.0,
                NearestNodeId = 1
            }
        };

        await importer.SaveToDatabaseAsync(nodes, edges, pois);

        Assert.Equal(2, await db.Nodes.CountAsync());
        Assert.Equal(2, await db.Edges.CountAsync());
        Assert.Equal(1, await db.PointsOfInterest.CountAsync());
    }

    [Fact]
    public async Task ImporterDeduplicatesOverlappingUndirectedSegments()
    {
        long keyA = VitoshaGeoJsonParser.PackCoordinateKey(42.5800, 23.2900);
        long keyB = VitoshaGeoJsonParser.PackCoordinateKey(42.5808, 23.2900);

        var extracted = new ExtractedGeoData(
            Vertices: new Dictionary<long, (double Latitude, double Longitude)>
            {
                [keyA] = (42.5800, 23.2900),
                [keyB] = (42.5808, 23.2900)
            },
            Segments:
            [
                new RawEdgeSegment(keyA, keyB, 95.0, "path", "ground", null, null),
                new RawEdgeSegment(keyB, keyA, 82.5, "path", "ground", null, null)
            ],
            Pois: []);

        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VitoshaDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new VitoshaDbContext(options);
        using var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"elevation":[1500.0,1510.0]}""", Encoding.UTF8, "application/json")
            }));
        using var httpClient = new HttpClient(handler);
        var elevationClient = new OpenMeteoElevationClient(httpClient, delayAsync: (_, _) => Task.CompletedTask);
        var importer = new VitoshaDataImporter(db, elevationClient);

        var (_, edges) = await importer.BuildElevatedGraphAsync(extracted);

        Assert.Equal(2, edges.Count);
        Assert.All(edges, e => Assert.Equal(82.5, e.LengthMeters));
        Assert.All(edges, e => Assert.False(e.IsExposedRidge));
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => handler(request, cancellationToken);
    }
}

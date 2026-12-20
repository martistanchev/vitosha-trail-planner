using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VitoshaRouter.Domain;
using VitoshaRouter.Domain.Models;
using VitoshaRouter.Infrastructure.Data;
using VitoshaRouter.Infrastructure.Import;

namespace VitoshaRouter.Tests;

public class SqliteGraphRepositoryTests
{
    [Fact]
    public void LoadsGraphFromInMemoryDbContextOptionsAndCachesInMemory()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        DbContextOptions<VitoshaDbContext> options = new DbContextOptionsBuilder<VitoshaDbContext>()
            .UseSqlite(connection)
            .Options;

        using (var db = new VitoshaDbContext(options))
        {
            db.Database.EnsureCreated();
            db.Nodes.AddRange(
                new Node { Id = 1, OsmId = 101, Latitude = 42.58, Longitude = 23.29, ElevationMeters = 1810 },
                new Node { Id = 2, OsmId = 102, Latitude = 42.59, Longitude = 23.29, ElevationMeters = 1850 },
                new Node { Id = 3, OsmId = 103, Latitude = 42.60, Longitude = 23.29, ElevationMeters = 1790 });
            db.Edges.AddRange(
                new Edge { Id = 1, FromNodeId = 1, ToNodeId = 2, LengthMeters = 80, ElevationDeltaMeters = 40, Slope = 0.5, TrailClass = TrailClass.RockyOrRidgeAbove1800m, IsExposedRidge = true },
                new Edge { Id = 2, FromNodeId = 2, ToNodeId = 1, LengthMeters = 80, ElevationDeltaMeters = -40, Slope = -0.5, TrailClass = TrailClass.RockyOrRidgeAbove1800m, IsExposedRidge = true });
            db.PointsOfInterest.Add(
                new PointOfInterest { Id = 1, Name = "Test Hut", Category = "hut", Latitude = 42.58, Longitude = 23.29, ElevationMeters = 1810, NearestNodeId = 1 });
            db.SaveChanges();
        }

        var repo = new SqliteGraphRepository(options);

        Assert.Equal(3, repo.GetNodes().Count);
        Assert.Equal(3, repo.GetAdjacencyList().Count);
        Assert.Single(repo.GetAdjacencyList()[1]);
        Assert.Single(repo.GetAdjacencyList()[2]);
        Assert.Empty(repo.GetAdjacencyList()[3]);
        Assert.Equal("Test Hut", Assert.Single(repo.GetPointsOfInterest()).Name);

        Assert.Same(repo.GetNodes(), repo.GetNodes());
        Assert.Same(repo.GetAdjacencyList(), repo.GetAdjacencyList());
        Assert.Same(repo.GetPointsOfInterest(), repo.GetPointsOfInterest());
    }

    [Fact]
    public void ConstructorThrowsFileNotFoundExceptionWithoutCreatingDatabaseFile()
    {
        string missingPath = Path.Combine(Path.GetTempPath(), $"vitosha-missing-{Guid.NewGuid():N}.db");

        Assert.Throws<FileNotFoundException>(() => new SqliteGraphRepository(missingPath));
        Assert.False(File.Exists(missingPath));
    }

    [Fact]
    public void LoadsPersistedVitoshaDatabaseWithValidGraphAndPoiInvariants()
    {
        var repo = new SqliteGraphRepository(FindRepoDatabasePath());

        var nodes = repo.GetNodes();
        var adjacency = repo.GetAdjacencyList();
        var pois = repo.GetPointsOfInterest();

        Assert.NotEmpty(nodes);
        Assert.Equal(nodes.Count, adjacency.Count);

        var edgeByEndpoints = new Dictionary<(int From, int To), Edge>();
        foreach (Edge edge in adjacency.Values.SelectMany(list => list))
        {
            Assert.True(nodes.ContainsKey(edge.FromNodeId));
            Assert.True(nodes.ContainsKey(edge.ToNodeId));
            Assert.InRange(edge.LengthMeters, 0.01, 100.01);
            Assert.True(Math.Abs(edge.Slope) < 1.0, $"Unexpected steep slope {edge.Slope} on edge {edge.Id}.");
            edgeByEndpoints[(edge.FromNodeId, edge.ToNodeId)] = edge;
        }

        foreach (Edge edge in edgeByEndpoints.Values)
        {
            Assert.True(edgeByEndpoints.TryGetValue((edge.ToNodeId, edge.FromNodeId), out Edge? reverse));
            Assert.Equal(edge.LengthMeters, reverse!.LengthMeters);
            Assert.Equal(-edge.ElevationDeltaMeters, reverse.ElevationDeltaMeters);
            Assert.Equal(-edge.Slope, reverse.Slope);
        }

        Assert.True(pois.Count >= 100, $"Expected at least 100 POIs (FR-01), found {pois.Count}.");
        var categories = pois.Select(p => p.Category).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("peak", categories);
        Assert.Contains("hut", categories);
        Assert.Contains("shelter", categories);
        Assert.Contains("fountain", categories);
        Assert.Contains("landmark", categories);

        foreach (PointOfInterest poi in pois)
        {
            Assert.False(string.IsNullOrWhiteSpace(poi.Name));
            Assert.True(nodes.ContainsKey(poi.NearestNodeId), $"POI '{poi.Name}' references missing node {poi.NearestNodeId}.");
        }

        foreach (IGrouping<string, PointOfInterest> sameNameGroup in pois.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            List<PointOfInterest> group = sameNameGroup.ToList();
            for (int i = 0; i < group.Count; i++)
            {
                for (int j = i + 1; j < group.Count; j++)
                {
                    double distanceMeters = RouteEvaluator.CalculateHaversineDistance(
                        group[i].Latitude, group[i].Longitude,
                        group[j].Latitude, group[j].Longitude);

                    Assert.True(
                        distanceMeters > PoiSnapper.DuplicateDistanceMeters,
                        $"Duplicate nearby POI '{sameNameGroup.Key}' ({distanceMeters:F1} m apart).");
                }
            }
        }
    }

    [Fact]
    public void PersistedVitoshaGraphIsSingleStronglyConnectedComponent()
    {
        var repo = new SqliteGraphRepository(FindRepoDatabasePath());

        var nodes = repo.GetNodes();
        var forward = repo.GetAdjacencyList();
        var reverse = nodes.Keys.ToDictionary(id => id, _ => new List<int>());

        foreach (Edge edge in forward.Values.SelectMany(list => list))
        {
            reverse[edge.ToNodeId].Add(edge.FromNodeId);
        }

        int root = nodes.Keys.First();
        int forwardReachable = CountReachable(root, id => forward[id].Select(e => e.ToNodeId));
        int reverseReachable = CountReachable(root, id => reverse[id]);

        Assert.Equal(nodes.Count, forwardReachable);
        Assert.Equal(nodes.Count, reverseReachable);
    }

    [Fact]
    public void PersistedVitoshaDatabaseContainsAllTrailheadsAndScenarioPois()
    {
        string dbPath = FindRepoDatabasePath();
        var repo = new SqliteGraphRepository(dbPath);

        var poiNames = repo.GetPointsOfInterest()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string trailheadsPath = Path.Combine(Path.GetDirectoryName(dbPath)!, "trailheads.json");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(trailheadsPath));
        foreach (JsonElement entry in doc.RootElement.EnumerateArray())
        {
            string name = entry.GetProperty("name").GetString()!;
            Assert.Contains(name, poiNames);
        }

        string[] scenarioPois =
        [
            "хижа Алеко",
            "Черни връх",
            "кв. Бояна",
            "Боянски водопад",
            "х. Момина скала",
            "кв. Княжево",
            "Златните мостове",
            "х. Кумата",
            "Самара",
            "х. Еделвайс"
        ];

        foreach (string poiName in scenarioPois)
        {
            Assert.Contains(poiName, poiNames);
        }
    }

    private static string FindRepoDatabasePath()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "data", "vitosha.db");
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        throw new FileNotFoundException("Could not locate repository data/vitosha.db.");
    }

    private static int CountReachable(int startId, Func<int, IEnumerable<int>> getNeighbors)
    {
        var visited = new HashSet<int> { startId };
        var queue = new Queue<int>();
        queue.Enqueue(startId);

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            foreach (int next in getNeighbors(current))
            {
                if (visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return visited.Count;
    }
}

using System.Collections.ObjectModel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VitoshaRouter.Application.Interfaces;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Infrastructure.Data;

public sealed class SqliteGraphRepository : IGraphRepository
{
    private readonly IReadOnlyDictionary<int, Node> _nodes;
    private readonly IReadOnlyDictionary<int, List<Edge>> _adjacencyList;
    private readonly IReadOnlyList<PointOfInterest> _pointsOfInterest;

    public SqliteGraphRepository(string databasePath)
        : this(BuildReadOnlyOptions(databasePath))
    {
    }

    public SqliteGraphRepository(DbContextOptions<VitoshaDbContext> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        using var db = new VitoshaDbContext(options);

        var nodes = db.Nodes
            .AsNoTracking()
            .ToDictionary(n => n.Id);

        var adjacency = nodes.Keys.ToDictionary(id => id, _ => new List<Edge>());
        foreach (Edge edge in db.Edges.AsNoTracking().OrderBy(e => e.Id))
        {
            if (adjacency.TryGetValue(edge.FromNodeId, out List<Edge>? outgoing) &&
                nodes.ContainsKey(edge.ToNodeId))
            {
                outgoing.Add(edge);
            }
        }

        var pois = db.PointsOfInterest
            .AsNoTracking()
            .OrderBy(p => p.Id)
            .ToList();

        _nodes = new ReadOnlyDictionary<int, Node>(nodes);
        _adjacencyList = new ReadOnlyDictionary<int, List<Edge>>(adjacency);
        _pointsOfInterest = new ReadOnlyCollection<PointOfInterest>(pois);
    }

    public IReadOnlyDictionary<int, Node> GetNodes() => _nodes;

    public IReadOnlyDictionary<int, List<Edge>> GetAdjacencyList() => _adjacencyList;

    public IReadOnlyList<PointOfInterest> GetPointsOfInterest() => _pointsOfInterest;

    private static DbContextOptions<VitoshaDbContext> BuildReadOnlyOptions(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        string fullPath = Path.GetFullPath(databasePath);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                $"Vitosha SQLite database not found at '{fullPath}'.",
                fullPath);
        }

        string connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();

        return new DbContextOptionsBuilder<VitoshaDbContext>()
            .UseSqlite(connectionString)
            .Options;
    }
}

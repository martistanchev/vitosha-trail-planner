using Microsoft.EntityFrameworkCore;
using VitoshaRouter.Domain.Models;
using VitoshaRouter.Infrastructure.Data;

namespace VitoshaRouter.Infrastructure.Import;

public sealed record ImportSummary(
    int RawVertexCount,
    int RawSegmentCount,
    int RawPoiCount,
    int SccNodeCount,
    int SccEdgeCount,
    int SnappedPoiCount,
    int DroppedPoiCount,
    int DeduplicatedPoiCount);

public sealed class VitoshaDataImporter
{
    private readonly VitoshaDbContext _dbContext;
    private readonly OpenMeteoElevationClient _elevationClient;

    public VitoshaDataImporter(VitoshaDbContext dbContext, OpenMeteoElevationClient elevationClient)
    {
        _dbContext = dbContext;
        _elevationClient = elevationClient;
    }

    public async Task<ImportSummary> RunFullImportAsync(
        string geoJsonPath,
        string? exclusionsPath = null,
        string? trailheadsPath = null,
        CancellationToken ct = default)
    {
        var parser = new VitoshaGeoJsonParser();
        ExtractedGeoData extracted = await parser.ParseAsync(geoJsonPath, exclusionsPath, trailheadsPath, ct);

        var (elevatedNodes, elevatedEdges) = await BuildElevatedGraphAsync(extracted, ct);
        var (sccNodes, sccEdges) = TarjanSccFilter.ExtractLargestComponent(elevatedNodes, elevatedEdges);
        var (smoothedNodes, smoothedEdges) = ElevationSmoother.Smooth(sccNodes, sccEdges);
        PoiSnapResult snapResult = PoiSnapper.Snap(extracted.Pois, smoothedNodes);

        await SaveToDatabaseAsync(smoothedNodes, smoothedEdges, snapResult.SnappedPois, ct);

        return new ImportSummary(
            extracted.Vertices.Count,
            extracted.Segments.Count,
            extracted.Pois.Count,
            smoothedNodes.Count,
            smoothedEdges.Count,
            snapResult.SnappedPois.Count,
            snapResult.DroppedTooFarCount,
            snapResult.DeduplicatedCount);
    }

    public async Task<(List<Node> Nodes, List<Edge> Edges)> BuildElevatedGraphAsync(
        ExtractedGeoData extracted,
        CancellationToken ct = default)
    {
        Dictionary<long, double> elevations = await _elevationClient.GetElevationsAsync(extracted.Vertices, ct);

        var uniqueSegments = new Dictionary<(long A, long B), RawEdgeSegment>();
        foreach (RawEdgeSegment seg in extracted.Segments)
        {
            if (seg.FromKey == seg.ToKey || seg.LengthMeters <= 0.01)
            {
                continue;
            }

            var undirectedKey = seg.FromKey < seg.ToKey
                ? (seg.FromKey, seg.ToKey)
                : (seg.ToKey, seg.FromKey);

            if (!uniqueSegments.TryGetValue(undirectedKey, out RawEdgeSegment? existing) ||
                seg.LengthMeters < existing.LengthMeters)
            {
                uniqueSegments[undirectedKey] = seg;
            }
        }

        var orderedKeys = extracted.Vertices.Keys.OrderBy(k => k).ToList();
        var nodes = new List<Node>(orderedKeys.Count);
        var keyToNode = new Dictionary<long, Node>(orderedKeys.Count);

        for (int i = 0; i < orderedKeys.Count; i++)
        {
            long key = orderedKeys[i];
            if (!elevations.TryGetValue(key, out double elevation))
            {
                throw new InvalidOperationException($"Missing elevation value for vertex key {key}.");
            }

            (double lat, double lon) = extracted.Vertices[key];
            var node = new Node
            {
                Id = i + 1,
                OsmId = key,
                Latitude = lat,
                Longitude = lon,
                ElevationMeters = Math.Round(elevation, 2)
            };

            nodes.Add(node);
            keyToNode[key] = node;
        }

        var edges = new List<Edge>(uniqueSegments.Count * 2);
        int edgeId = 1;

        foreach (RawEdgeSegment seg in uniqueSegments.Values)
        {
            if (!keyToNode.TryGetValue(seg.FromKey, out Node? from) ||
                !keyToNode.TryGetValue(seg.ToKey, out Node? to))
            {
                continue;
            }

            double meanElevation = (from.ElevationMeters + to.ElevationMeters) / 2.0;
            TrailClass trailClass = TrailClassMapper.Classify(
                seg.Highway, seg.Surface, seg.SacScale, seg.TrackType, meanElevation);
            bool isExposedRidge = TrailClassMapper.IsExposedRidge(meanElevation);

            double lengthMeters = Math.Round(seg.LengthMeters, 2);
            double dzForward = Math.Round(to.ElevationMeters - from.ElevationMeters, 2);
            double slopeForward = Math.Round(dzForward / lengthMeters, 5);

            edges.Add(new Edge
            {
                Id = edgeId++,
                FromNodeId = from.Id,
                ToNodeId = to.Id,
                LengthMeters = lengthMeters,
                ElevationDeltaMeters = dzForward,
                Slope = slopeForward,
                TrailClass = trailClass,
                IsExposedRidge = isExposedRidge
            });

            edges.Add(new Edge
            {
                Id = edgeId++,
                FromNodeId = to.Id,
                ToNodeId = from.Id,
                LengthMeters = lengthMeters,
                ElevationDeltaMeters = -dzForward,
                Slope = -slopeForward,
                TrailClass = trailClass,
                IsExposedRidge = isExposedRidge
            });
        }

        return (nodes, edges);
    }

    public async Task SaveToDatabaseAsync(
        IReadOnlyList<Node> nodes,
        IReadOnlyList<Edge> edges,
        IReadOnlyList<PointOfInterest> pois,
        CancellationToken ct = default)
    {
        await _dbContext.Database.EnsureCreatedAsync(ct);

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        await _dbContext.PointsOfInterest.ExecuteDeleteAsync(ct);
        await _dbContext.Edges.ExecuteDeleteAsync(ct);
        await _dbContext.Nodes.ExecuteDeleteAsync(ct);

        await _dbContext.Nodes.AddRangeAsync(nodes, ct);
        await _dbContext.SaveChangesAsync(ct);

        await _dbContext.Edges.AddRangeAsync(edges, ct);
        await _dbContext.SaveChangesAsync(ct);

        await _dbContext.PointsOfInterest.AddRangeAsync(pois, ct);
        await _dbContext.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
    }
}

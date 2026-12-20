using VitoshaRouter.Domain;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Infrastructure.Import;

public sealed record PoiSnapResult(
    List<PointOfInterest> SnappedPois,
    int DroppedTooFarCount,
    int DeduplicatedCount);

public static class PoiSnapper
{
    public const double MaxSnapDistanceMeters = 100.0;
    public const double DuplicateDistanceMeters = 50.0;

    public static PoiSnapResult Snap(
        IReadOnlyList<RawPoiRecord> rawPois,
        IReadOnlyList<Node> sccNodes)
    {
        if (sccNodes.Count == 0)
        {
            return new PoiSnapResult([], rawPois.Count, 0);
        }

        var candidates = new List<SnappedCandidate>();
        int droppedTooFar = 0;

        foreach (RawPoiRecord raw in rawPois)
        {
            Node? nearestNode = null;
            double minDistance = double.PositiveInfinity;

            foreach (Node node in sccNodes)
            {
                double distance = RouteEvaluator.CalculateHaversineDistance(
                    raw.Latitude, raw.Longitude, node.Latitude, node.Longitude);

                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearestNode = node;
                }
            }

            if (nearestNode is null || minDistance > MaxSnapDistanceMeters)
            {
                droppedTooFar++;
                continue;
            }

            double elevation = raw.OsmElevationMeters.HasValue
                ? Math.Round(raw.OsmElevationMeters.Value, 2)
                : nearestNode.ElevationMeters;

            candidates.Add(new SnappedCandidate(
                raw.Name,
                raw.Category,
                raw.Latitude,
                raw.Longitude,
                elevation,
                nearestNode.Id,
                minDistance,
                raw.OsmElevationMeters.HasValue));
        }

        var unique = new List<SnappedCandidate>(candidates.Count);
        int deduplicated = 0;

        foreach (SnappedCandidate candidate in candidates)
        {
            int existingIndex = unique.FindIndex(existing =>
                string.Equals(existing.Name, candidate.Name, StringComparison.OrdinalIgnoreCase) &&
                RouteEvaluator.CalculateHaversineDistance(
                    existing.Latitude, existing.Longitude, candidate.Latitude, candidate.Longitude) <= DuplicateDistanceMeters);

            if (existingIndex < 0)
            {
                unique.Add(candidate);
                continue;
            }

            deduplicated++;
            if (IsPreferred(candidate, unique[existingIndex]))
            {
                unique[existingIndex] = candidate;
            }
        }

        var snappedPois = unique
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.NearestNodeId)
            .Select((p, idx) => new PointOfInterest
            {
                Id = idx + 1,
                Name = p.Name,
                Category = p.Category,
                Latitude = p.Latitude,
                Longitude = p.Longitude,
                ElevationMeters = p.ElevationMeters,
                NearestNodeId = p.NearestNodeId
            })
            .ToList();

        return new PoiSnapResult(snappedPois, droppedTooFar, deduplicated);
    }

    private static bool IsPreferred(SnappedCandidate candidate, SnappedCandidate existing)
    {
        if (candidate.HasOsmElevation != existing.HasOsmElevation)
        {
            return candidate.HasOsmElevation;
        }

        return candidate.SnapDistanceMeters < existing.SnapDistanceMeters;
    }

    private sealed record SnappedCandidate(
        string Name,
        string Category,
        double Latitude,
        double Longitude,
        double ElevationMeters,
        int NearestNodeId,
        double SnapDistanceMeters,
        bool HasOsmElevation);
}

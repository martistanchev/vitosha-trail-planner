using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Infrastructure.Import;

public static class ElevationSmoother
{
    public const double DefaultRadiusMeters = 150.0;
    public const double DefaultSigmaMeters = 75.0;

    public static (List<Node> Nodes, List<Edge> Edges) Smooth(
        IReadOnlyList<Node> nodes,
        IReadOnlyList<Edge> edges,
        double radiusMeters = DefaultRadiusMeters,
        double sigmaMeters = DefaultSigmaMeters)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radiusMeters);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sigmaMeters);

        if (nodes.Count == 0)
        {
            return ([], []);
        }

        var nodeById = new Dictionary<int, Node>(nodes.Count);
        var adjacency = new Dictionary<int, List<(int ToNodeId, double LengthMeters)>>(nodes.Count);

        foreach (Node node in nodes)
        {
            nodeById[node.Id] = node;
            adjacency[node.Id] = [];
        }

        foreach (Edge edge in edges)
        {
            if (adjacency.TryGetValue(edge.FromNodeId, out var neighbors) &&
                nodeById.ContainsKey(edge.ToNodeId))
            {
                neighbors.Add((edge.ToNodeId, edge.LengthMeters));
            }
        }

        double twoSigmaSquared = 2.0 * sigmaMeters * sigmaMeters;
        var smoothedById = new Dictionary<int, Node>(nodes.Count);
        var smoothedNodes = new List<Node>(nodes.Count);

        foreach (Node node in nodes)
        {
            double smoothedElevation = ComputeSmoothedElevation(
                node.Id, nodeById, adjacency, radiusMeters, twoSigmaSquared);

            var updated = new Node
            {
                Id = node.Id,
                OsmId = node.OsmId,
                Latitude = node.Latitude,
                Longitude = node.Longitude,
                ElevationMeters = smoothedElevation
            };

            smoothedNodes.Add(updated);
            smoothedById[updated.Id] = updated;
        }

        var smoothedEdges = new List<Edge>(edges.Count);
        foreach (Edge edge in edges)
        {
            if (!smoothedById.TryGetValue(edge.FromNodeId, out Node? from) ||
                !smoothedById.TryGetValue(edge.ToNodeId, out Node? to))
            {
                continue;
            }

            double dz = Math.Round(to.ElevationMeters - from.ElevationMeters, 2);
            double slope = edge.LengthMeters > 0
                ? Math.Round(dz / edge.LengthMeters, 5)
                : 0.0;

            double meanElevation = (from.ElevationMeters + to.ElevationMeters) / 2.0;
            bool isExposedRidge = TrailClassMapper.IsExposedRidge(meanElevation);
            TrailClass trailClass = edge.TrailClass == TrailClass.ForestPathBelow1800m && isExposedRidge
                ? TrailClass.RockyOrRidgeAbove1800m
                : edge.TrailClass;

            smoothedEdges.Add(new Edge
            {
                Id = edge.Id,
                FromNodeId = edge.FromNodeId,
                ToNodeId = edge.ToNodeId,
                LengthMeters = edge.LengthMeters,
                ElevationDeltaMeters = dz,
                Slope = slope,
                TrailClass = trailClass,
                IsExposedRidge = isExposedRidge
            });
        }

        return (smoothedNodes, smoothedEdges);
    }

    private static double ComputeSmoothedElevation(
        int startId,
        Dictionary<int, Node> nodeById,
        Dictionary<int, List<(int ToNodeId, double LengthMeters)>> adjacency,
        double radiusMeters,
        double twoSigmaSquared)
    {
        var distances = new Dictionary<int, double> { [startId] = 0.0 };
        var queue = new PriorityQueue<int, double>();
        queue.Enqueue(startId, 0.0);

        double weightedSum = 0.0;
        double weightTotal = 0.0;

        while (queue.TryDequeue(out int currentId, out double distance))
        {
            if (distance > distances[currentId])
            {
                continue;
            }

            double weight = Math.Exp(-(distance * distance) / twoSigmaSquared);
            weightedSum += weight * nodeById[currentId].ElevationMeters;
            weightTotal += weight;

            foreach ((int neighborId, double length) in adjacency[currentId])
            {
                double nextDistance = distance + length;
                if (nextDistance > radiusMeters)
                {
                    continue;
                }

                if (!distances.TryGetValue(neighborId, out double existing) || nextDistance < existing)
                {
                    distances[neighborId] = nextDistance;
                    queue.Enqueue(neighborId, nextDistance);
                }
            }
        }

        return Math.Round(weightedSum / weightTotal, 2);
    }
}

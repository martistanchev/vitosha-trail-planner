using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Infrastructure.Import;

public static class TarjanSccFilter
{
    public static (List<Node> Nodes, List<Edge> Edges) ExtractLargestComponent(
        IReadOnlyList<Node> nodes,
        IReadOnlyList<Edge> edges)
    {
        if (nodes.Count == 0)
        {
            return ([], []);
        }

        var adjacency = new Dictionary<int, List<int>>(nodes.Count);
        foreach (Node node in nodes)
        {
            adjacency[node.Id] = [];
        }

        foreach (Edge edge in edges)
        {
            if (adjacency.TryGetValue(edge.FromNodeId, out List<int>? neighbors) &&
                adjacency.ContainsKey(edge.ToNodeId))
            {
                neighbors.Add(edge.ToNodeId);
            }
        }

        var index = new Dictionary<int, int>(nodes.Count);
        var lowLink = new Dictionary<int, int>(nodes.Count);
        var onStack = new HashSet<int>();
        var tarjanStack = new Stack<int>();
        var callStack = new Stack<TraversalFrame>();
        var components = new List<List<int>>();
        int nextIndex = 0;

        void PushNode(int nodeId)
        {
            index[nodeId] = nextIndex;
            lowLink[nodeId] = nextIndex;
            nextIndex++;
            tarjanStack.Push(nodeId);
            onStack.Add(nodeId);
            callStack.Push(new TraversalFrame(nodeId));
        }

        foreach (Node startNode in nodes)
        {
            if (index.ContainsKey(startNode.Id))
            {
                continue;
            }

            PushNode(startNode.Id);

            while (callStack.Count > 0)
            {
                TraversalFrame frame = callStack.Peek();
                List<int> neighbors = adjacency[frame.NodeId];

                if (frame.EdgeIndex < neighbors.Count)
                {
                    int neighborId = neighbors[frame.EdgeIndex++];
                    if (!index.ContainsKey(neighborId))
                    {
                        PushNode(neighborId);
                    }
                    else if (onStack.Contains(neighborId))
                    {
                        lowLink[frame.NodeId] = Math.Min(lowLink[frame.NodeId], index[neighborId]);
                    }
                }
                else
                {
                    callStack.Pop();

                    if (callStack.Count > 0)
                    {
                        int parentId = callStack.Peek().NodeId;
                        lowLink[parentId] = Math.Min(lowLink[parentId], lowLink[frame.NodeId]);
                    }

                    if (lowLink[frame.NodeId] == index[frame.NodeId])
                    {
                        var component = new List<int>();
                        while (true)
                        {
                            int memberId = tarjanStack.Pop();
                            onStack.Remove(memberId);
                            component.Add(memberId);
                            if (memberId == frame.NodeId)
                            {
                                break;
                            }
                        }

                        components.Add(component);
                    }
                }
            }
        }

        List<int> largestComponent = components
            .OrderByDescending(c => c.Count)
            .ThenBy(c => c.Min())
            .First();

        var keptIds = largestComponent.ToHashSet();
        var oldToNewId = new Dictionary<int, int>(keptIds.Count);
        var compactedNodes = new List<Node>(keptIds.Count);

        int newNodeId = 1;
        foreach (Node node in nodes.Where(n => keptIds.Contains(n.Id)).OrderBy(n => n.Id))
        {
            oldToNewId[node.Id] = newNodeId;
            compactedNodes.Add(new Node
            {
                Id = newNodeId++,
                OsmId = node.OsmId,
                Latitude = node.Latitude,
                Longitude = node.Longitude,
                ElevationMeters = node.ElevationMeters
            });
        }

        var compactedEdges = new List<Edge>();
        int newEdgeId = 1;
        foreach (Edge edge in edges)
        {
            if (!oldToNewId.TryGetValue(edge.FromNodeId, out int newFrom) ||
                !oldToNewId.TryGetValue(edge.ToNodeId, out int newTo))
            {
                continue;
            }

            compactedEdges.Add(new Edge
            {
                Id = newEdgeId++,
                FromNodeId = newFrom,
                ToNodeId = newTo,
                LengthMeters = edge.LengthMeters,
                ElevationDeltaMeters = edge.ElevationDeltaMeters,
                Slope = edge.Slope,
                TrailClass = edge.TrailClass,
                IsExposedRidge = edge.IsExposedRidge
            });
        }

        return (compactedNodes, compactedEdges);
    }

    private sealed class TraversalFrame(int nodeId)
    {
        public int NodeId { get; } = nodeId;
        public int EdgeIndex { get; set; }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using VitoshaRouter.Domain;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Application;

public class ModeARoutePlanner
{
    public RouteResult PlanMinTimeRoute(
        IReadOnlyDictionary<int, Node> nodesById,
        IReadOnlyDictionary<int, List<Edge>> adjacencyList,
        WeatherData weather,
        RouteRequest request)
    {
        if (!nodesById.TryGetValue(request.StartNodeId, out var startNode) ||
            !nodesById.TryGetValue(request.EndNodeId, out var endNode))
        {
            return Fail("INVALID_NODES", "Началната или крайната точка не е намерена в графа.", weather);
        }

        var mandatoryIds = request.MandatoryNodeIds?.Distinct().ToList() ?? new List<int>();
        if (mandatoryIds.Count > 5)
        {
            return Fail("TOO_MANY_MANDATORY_POIS", "Позволени са най-много 5 задължителни междинни обекта.", weather);
        }

        foreach (int id in mandatoryIds)
        {
            if (!nodesById.ContainsKey(id))
            {
                return Fail("INVALID_MANDATORY_NODE", $"Задължителен обект с ID {id} липсва в графа.", weather);
            }
        }

        // Изчисляваме метриките на ребрата и филтрираме по D_max
        var allowedAdjacency = new Dictionary<int, List<(Edge Edge, DynamicEdgeMetrics Metrics)>>();
        double maxEffort = 0.0;
        double maxDifficultySeen = 0.0;

        foreach (var kvp in adjacencyList)
        {
            var filteredEdges = new List<(Edge, DynamicEdgeMetrics)>();
            foreach (var edge in kvp.Value)
            {
                var metrics = RouteEvaluator.EvaluateEdgeMetrics(edge, weather);
                if (metrics.DifficultyIndex <= request.MaxDifficultyIndex)
                {
                    filteredEdges.Add((edge, metrics));
                }
            }
            allowedAdjacency[kvp.Key] = filteredEdges;
        }

        // Ключови точки: [0] = Start, [1..k] = Mandatory, [k+1] = End
        var waypoints = new List<int> { request.StartNodeId };
        waypoints.AddRange(mandatoryIds);
        waypoints.Add(request.EndNodeId);

        int nWaypoints = waypoints.Count;
        var distMatrix = new double[nWaypoints, nWaypoints];
        var pathMatrix = new List<int>[nWaypoints, nWaypoints];

        for (int i = 0; i < nWaypoints; i++)
        {
            var (distances, previousNode) = RunDijkstraMinTime(
                waypoints[i],
                allowedAdjacency,
                m => m.TimeMinutes);

            for (int j = 0; j < nWaypoints; j++)
            {
                distMatrix[i, j] = distances.TryGetValue(waypoints[j], out double d) ? d : double.PositiveInfinity;
                pathMatrix[i, j] = ReconstructPath(waypoints[i], waypoints[j], previousNode);
            }
        }

        // Търсене на най-добра пермутация на задължителните точки (индекси 1 .. nWaypoints - 2)
        int mandatoryCount = mandatoryIds.Count;
        var visited = new bool[mandatoryCount];
        var currentOrder = new List<int>(mandatoryCount);
        var bestOrder = new List<int>();
        double bestTime = double.PositiveInfinity;

        void BranchAndBound(int currentWaypointIndex, double currentTime)
        {
            if (currentTime >= bestTime || currentTime > request.MaxTimeMinutes)
            {
                return;
            }

            if (currentOrder.Count == mandatoryCount)
            {
                double totalTime = currentTime + distMatrix[currentWaypointIndex, nWaypoints - 1];
                if (totalTime < bestTime && totalTime <= request.MaxTimeMinutes)
                {
                    bestTime = totalTime;
                    bestOrder = new List<int>(currentOrder);
                }
                return;
            }

            for (int m = 0; m < mandatoryCount; m++)
            {
                if (visited[m])
                {
                    continue;
                }

                int nextWaypointIndex = m + 1;
                double stepTime = distMatrix[currentWaypointIndex, nextWaypointIndex];
                if (double.IsInfinity(stepTime))
                {
                    continue;
                }

                double nextTime = currentTime + stepTime;
                if (nextTime < bestTime && nextTime <= request.MaxTimeMinutes)
                {
                    visited[m] = true;
                    currentOrder.Add(nextWaypointIndex);

                    BranchAndBound(nextWaypointIndex, nextTime);

                    currentOrder.RemoveAt(currentOrder.Count - 1);
                    visited[m] = false;
                }
            }
        }

        BranchAndBound(0, 0.0);

        if (double.IsInfinity(bestTime))
        {
            // Проверяваме дали има валиден път без ограничение T_max, за да дадем T_min
            double bestUnconstrainedTime = FindBestUnconstrainedTime(distMatrix, mandatoryCount);
            if (!double.IsInfinity(bestUnconstrainedTime))
            {
                return new RouteResult(
                    IsSuccess: false,
                    ErrorCode: "TIME_LIMIT_EXCEEDED",
                    DiagnosticMessage: $"Заданият времеви лимит ({request.MaxTimeMinutes:F0} мин) е недостатъчен. Минимално възможното време е {bestUnconstrainedTime:F0} мин.",
                    TotalTimeMinutes: 0,
                    TotalEffortWeight: 0,
                    MaxEdgeDifficulty: 0,
                    MinPossibleTimeMinutes: bestUnconstrainedTime,
                    MinRequiredDifficultyThreshold: null,
                    PathNodes: new List<Node>(),
                    AppliedWeather: weather);
            }

            return Fail("NO_ROUTE_FOUND", "Не е намерен допустим маршрут при зададените ограничения за трудност и обекти.", weather);
        }

        // Сглобяваме пълния списък от възли и смятаме усилие и макс. трудност по реалния път
        var sequence = new List<int> { 0 };
        sequence.AddRange(bestOrder);
        sequence.Add(nWaypoints - 1);

        var fullNodeIds = new List<int>();
        for (int i = 0; i < sequence.Count - 1; i++)
        {
            var segment = pathMatrix[sequence[i], sequence[i + 1]];
            if (segment.Count == 0)
            {
                return Fail("PATH_RECONSTRUCTION_ERROR", "Грешка при възстановяване на маршрута.", weather);
            }

            if (i > 0 && segment[0] == fullNodeIds[^1])
            {
                fullNodeIds.AddRange(segment.Skip(1));
            }
            else
            {
                fullNodeIds.AddRange(segment);
            }
        }

        double totalEffort = 0.0;
        double maxDifficulty = 0.0;
        for (int i = 0; i < fullNodeIds.Count - 1; i++)
        {
            int u = fullNodeIds[i];
            int v = fullNodeIds[i + 1];
            if (allowedAdjacency.TryGetValue(u, out var edges))
            {
                var chosen = edges
                    .Where(x => x.Edge.ToNodeId == v)
                    .OrderBy(x => x.Metrics.TimeMinutes)
                    .FirstOrDefault();

                if (chosen.Edge != null)
                {
                    totalEffort += chosen.Metrics.EffortWeight;
                    if (chosen.Metrics.DifficultyIndex > maxDifficulty)
                    {
                        maxDifficulty = chosen.Metrics.DifficultyIndex;
                    }
                }
            }
        }

        var pathNodes = fullNodeIds
            .Where(id => nodesById.ContainsKey(id))
            .Select(id => nodesById[id])
            .ToList();

        return new RouteResult(
            IsSuccess: true,
            ErrorCode: null,
            DiagnosticMessage: null,
            TotalTimeMinutes: bestTime,
            TotalEffortWeight: totalEffort,
            MaxEdgeDifficulty: maxDifficulty,
            MinPossibleTimeMinutes: bestTime,
            MinRequiredDifficultyThreshold: null,
            PathNodes: pathNodes,
            AppliedWeather: weather);
    }

    private static (Dictionary<int, double> Distances, Dictionary<int, int> Previous) RunDijkstraMinTime(
        int sourceNodeId,
        IReadOnlyDictionary<int, List<(Edge Edge, DynamicEdgeMetrics Metrics)>> adjacency,
        Func<DynamicEdgeMetrics, double> weightSelector)
    {
        var distances = new Dictionary<int, double> { [sourceNodeId] = 0.0 };
        var previous = new Dictionary<int, int>();
        var queue = new PriorityQueue<int, double>();
        queue.Enqueue(sourceNodeId, 0.0);

        while (queue.TryDequeue(out int current, out double currentDist))
        {
            if (distances.TryGetValue(current, out double recorded) && currentDist > recorded)
            {
                continue;
            }

            if (!adjacency.TryGetValue(current, out var neighbors))
            {
                continue;
            }

            foreach (var (edge, metrics) in neighbors)
            {
                double weight = weightSelector(metrics);
                double nextDist = currentDist + weight;

                if (!distances.TryGetValue(edge.ToNodeId, out double existingDist) || nextDist < existingDist)
                {
                    distances[edge.ToNodeId] = nextDist;
                    previous[edge.ToNodeId] = current;
                    queue.Enqueue(edge.ToNodeId, nextDist);
                }
            }
        }

        return (distances, previous);
    }

    private static List<int> ReconstructPath(int start, int end, IReadOnlyDictionary<int, int> previous)
    {
        var path = new List<int>();
        int current = end;

        while (current != start)
        {
            path.Add(current);
            if (!previous.TryGetValue(current, out current))
            {
                return new List<int>();
            }
        }

        path.Add(start);
        path.Reverse();
        return path;
    }

    private static double FindBestUnconstrainedTime(double[,] distMatrix, int mandatoryCount)
    {
        int nWaypoints = mandatoryCount + 2;
        var visited = new bool[mandatoryCount];
        double best = double.PositiveInfinity;

        void Dfs(int currIdx, int count, double accTime)
        {
            if (accTime >= best)
            {
                return;
            }

            if (count == mandatoryCount)
            {
                double total = accTime + distMatrix[currIdx, nWaypoints - 1];
                if (total < best)
                {
                    best = total;
                }
                return;
            }

            for (int m = 0; m < mandatoryCount; m++)
            {
                if (visited[m])
                {
                    continue;
                }

                int nextIdx = m + 1;
                double step = distMatrix[currIdx, nextIdx];
                if (double.IsInfinity(step))
                {
                    continue;
                }

                visited[m] = true;
                Dfs(nextIdx, count + 1, accTime + step);
                visited[m] = false;
            }
        }

        Dfs(0, 0, 0.0);
        return best;
    }

    private static RouteResult Fail(string code, string message, WeatherData weather)
    {
        return new RouteResult(
            IsSuccess: false,
            ErrorCode: code,
            DiagnosticMessage: message,
            TotalTimeMinutes: 0,
            TotalEffortWeight: 0,
            MaxEdgeDifficulty: 0,
            MinPossibleTimeMinutes: null,
            MinRequiredDifficultyThreshold: null,
            PathNodes: new List<Node>(),
            AppliedWeather: weather);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using VitoshaRouter.Domain;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Application;

public class ModeBRoutePlanner
{
    private const int MaxLabelsPerState = 10;

    private sealed record ParetoLabel(
        double TimeMinutes,
        double EffortWeight,
        List<int> NodeIds,
        int VisitedMask);

    private sealed record SearchState(
        int NodeId,
        int VisitedMask,
        int LabelIndex);

    public RouteResult PlanMinEffortWithinTimeLimit(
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

        // Филтрираме ребрата по максимална трудност D_max
        var allowedAdjacency = new Dictionary<int, List<(Edge Edge, DynamicEdgeMetrics Metrics)>>();
        foreach (var kvp in adjacencyList)
        {
            var list = new List<(Edge, DynamicEdgeMetrics)>();
            foreach (var edge in kvp.Value)
            {
                var metrics = RouteEvaluator.EvaluateEdgeMetrics(edge, weather);
                if (metrics.DifficultyIndex <= request.MaxDifficultyIndex)
                {
                    list.Add((edge, metrics));
                }
            }
            allowedAdjacency[kvp.Key] = list;
        }

        // Битова маска за задължителните обекти
        var mandatoryBitByNodeId = new Dictionary<int, int>();
        for (int i = 0; i < mandatoryIds.Count; i++)
        {
            mandatoryBitByNodeId[mandatoryIds[i]] = 1 << i;
        }

        int fullMask = (1 << mandatoryIds.Count) - 1;
        int initialMask = mandatoryBitByNodeId.TryGetValue(request.StartNodeId, out int startBit) ? startBit : 0;

        // Долна граница за оставащо време (евклидово разстояние / 6 km/h -> минути)
        double EstimateRemainingMinTimeMinutes(int currentNodeId, int currentMask)
        {
            if (!nodesById.TryGetValue(currentNodeId, out var curr))
            {
                return 0.0;
            }

            double minMeters = double.PositiveInfinity;
            if (currentMask == fullMask)
            {
                minMeters = RouteEvaluator.CalculateHaversineDistance(
                    curr.Latitude, curr.Longitude, endNode.Latitude, endNode.Longitude);
            }
            else
            {
                for (int i = 0; i < mandatoryIds.Count; i++)
                {
                    if ((currentMask & (1 << i)) == 0 && nodesById.TryGetValue(mandatoryIds[i], out var reqNode))
                    {
                        double d = RouteEvaluator.CalculateHaversineDistance(
                            curr.Latitude, curr.Longitude, reqNode.Latitude, reqNode.Longitude);
                        if (d < minMeters)
                        {
                            minMeters = d;
                        }
                    }
                }
            }

            if (double.IsInfinity(minMeters))
            {
                return 0.0;
            }

            // Максимална скорост ~6 km/h = 100 m/min
            return minMeters / 100.0;
        }

        var labelsByState = new Dictionary<(int NodeId, int Mask), List<ParetoLabel>>();
        var queue = new PriorityQueue<SearchState, double>();

        var initialLabel = new ParetoLabel(
            TimeMinutes: 0.0,
            EffortWeight: 0.0,
            NodeIds: new List<int> { request.StartNodeId },
            VisitedMask: initialMask);

        var startKey = (request.StartNodeId, initialMask);
        labelsByState[startKey] = new List<ParetoLabel> { initialLabel };
        queue.Enqueue(new SearchState(request.StartNodeId, initialMask, 0), 0.0);

        ParetoLabel? bestSolution = null;

        while (queue.TryDequeue(out var state, out _))
        {
            var stateKey = (state.NodeId, state.VisitedMask);
            if (!labelsByState.TryGetValue(stateKey, out var stateLabels) || state.LabelIndex >= stateLabels.Count)
            {
                continue;
            }

            var currentLabel = stateLabels[state.LabelIndex];

            if (currentLabel.TimeMinutes > request.MaxTimeMinutes)
            {
                continue;
            }

            if (bestSolution != null && currentLabel.EffortWeight >= bestSolution.EffortWeight)
            {
                continue;
            }

            if (state.NodeId == request.EndNodeId && state.VisitedMask == fullMask)
            {
                if (bestSolution == null || currentLabel.EffortWeight < bestSolution.EffortWeight)
                {
                    bestSolution = currentLabel;
                }
                continue;
            }

            if (!allowedAdjacency.TryGetValue(state.NodeId, out var neighbors))
            {
                continue;
            }

            foreach (var (edge, metrics) in neighbors)
            {
                double nextTime = currentLabel.TimeMinutes + metrics.TimeMinutes;
                if (nextTime > request.MaxTimeMinutes)
                {
                    continue;
                }

                double lowerBoundTotalTime = nextTime + EstimateRemainingMinTimeMinutes(edge.ToNodeId, state.VisitedMask);
                if (lowerBoundTotalTime > request.MaxTimeMinutes)
                {
                    continue;
                }

                double nextEffort = currentLabel.EffortWeight + metrics.EffortWeight;
                if (bestSolution != null && nextEffort >= bestSolution.EffortWeight)
                {
                    continue;
                }

                int nextMask = state.VisitedMask;
                if (mandatoryBitByNodeId.TryGetValue(edge.ToNodeId, out int bit))
                {
                    nextMask |= bit;
                }

                var nextNodeIds = new List<int>(currentLabel.NodeIds.Count + 1);
                nextNodeIds.AddRange(currentLabel.NodeIds);
                nextNodeIds.Add(edge.ToNodeId);

                var candidate = new ParetoLabel(nextTime, nextEffort, nextNodeIds, nextMask);
                var nextKey = (edge.ToNodeId, nextMask);

                if (!labelsByState.TryGetValue(nextKey, out var nextList))
                {
                    nextList = new List<ParetoLabel>();
                    labelsByState[nextKey] = nextList;
                }

                if (TryAddParetoLabel(nextList, candidate, out int insertedIndex))
                {
                    queue.Enqueue(new SearchState(edge.ToNodeId, nextMask, insertedIndex), candidate.EffortWeight);
                }
            }
        }

        if (bestSolution == null)
        {
            return Fail("NO_FEASIBLE_EFFORT_ROUTE", "Не е намерен допустим маршрут по усилие в рамките на зададения времеви лимит и трудност.", weather);
        }

        double maxDifficulty = 0.0;
        for (int i = 0; i < bestSolution.NodeIds.Count - 1; i++)
        {
            int u = bestSolution.NodeIds[i];
            int v = bestSolution.NodeIds[i + 1];
            if (allowedAdjacency.TryGetValue(u, out var edges))
            {
                var chosen = edges
                    .Where(x => x.Edge.ToNodeId == v)
                    .OrderBy(x => x.Metrics.EffortWeight)
                    .FirstOrDefault();

                if (chosen.Edge != null && chosen.Metrics.DifficultyIndex > maxDifficulty)
                {
                    maxDifficulty = chosen.Metrics.DifficultyIndex;
                }
            }
        }

        var pathNodes = bestSolution.NodeIds
            .Where(id => nodesById.ContainsKey(id))
            .Select(id => nodesById[id])
            .ToList();

        return new RouteResult(
            IsSuccess: true,
            ErrorCode: null,
            DiagnosticMessage: null,
            TotalTimeMinutes: bestSolution.TimeMinutes,
            TotalEffortWeight: bestSolution.EffortWeight,
            MaxEdgeDifficulty: maxDifficulty,
            MinPossibleTimeMinutes: null,
            MinRequiredDifficultyThreshold: null,
            PathNodes: pathNodes,
            AppliedWeather: weather);
    }

    private static bool TryAddParetoLabel(List<ParetoLabel> labels, ParetoLabel candidate, out int insertedIndex)
    {
        insertedIndex = -1;

        // Ако съществува етикет с по-малко или равно време и по-малко или равно усилие, кандидатът е доминиран
        foreach (var existing in labels)
        {
            if (existing.TimeMinutes <= candidate.TimeMinutes && existing.EffortWeight <= candidate.EffortWeight)
            {
                return false;
            }
        }

        // Премахваме етикети, които новият кандидат доминира
        labels.RemoveAll(existing =>
            candidate.TimeMinutes <= existing.TimeMinutes && candidate.EffortWeight <= existing.EffortWeight);

        labels.Add(candidate);

        // Ограничаваме до MaxLabelsPerState (L_max = 10), като винаги пазим етикета с минимално време
        if (labels.Count > MaxLabelsPerState)
        {
            var minTimeLabel = labels.OrderBy(l => l.TimeMinutes).First();
            var remaining = labels
                .Where(l => !ReferenceEquals(l, minTimeLabel))
                .OrderBy(l => l.EffortWeight)
                .Take(MaxLabelsPerState - 1)
                .ToList();

            if (!remaining.Contains(minTimeLabel))
            {
                remaining.Add(minTimeLabel);
            }

            labels.Clear();
            labels.AddRange(remaining);
        }

        insertedIndex = labels.IndexOf(candidate);
        return insertedIndex >= 0;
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

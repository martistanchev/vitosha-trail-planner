using System;
using System.Collections.Generic;
using System.Linq;
using VitoshaRouter.Application;
using VitoshaRouter.Domain;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Tests;

public class UnitTest1
{
    private static (Dictionary<int, Node> Nodes, Dictionary<int, List<Edge>> Adj) BuildNineNodeTestGraph()
    {
        var nodesList = new List<Node>
        {
            new() { Id = 1, OsmId = 1001, Latitude = 42.6550, Longitude = 23.3180, ElevationMeters = 810 },
            new() { Id = 2, OsmId = 1002, Latitude = 42.6260, Longitude = 23.3370, ElevationMeters = 920 },
            new() { Id = 3, OsmId = 1003, Latitude = 42.6340, Longitude = 23.3080, ElevationMeters = 950 },
            new() { Id = 4, OsmId = 1004, Latitude = 42.6420, Longitude = 23.2980, ElevationMeters = 1220 },
            new() { Id = 5, OsmId = 1005, Latitude = 42.5830, Longitude = 23.2910, ElevationMeters = 1810 },
            new() { Id = 6, OsmId = 1006, Latitude = 42.6200, Longitude = 23.2920, ElevationMeters = 1260 },
            new() { Id = 7, OsmId = 1007, Latitude = 42.6270, Longitude = 23.2550, ElevationMeters = 1410 },
            new() { Id = 8, OsmId = 1008, Latitude = 42.5650, Longitude = 23.2780, ElevationMeters = 2290 },
            new() { Id = 9, OsmId = 1009, Latitude = 42.6460, Longitude = 23.2680, ElevationMeters = 1348 }
        };

        var nodesById = nodesList.ToDictionary(n => n.Id);
        var adj = nodesList.ToDictionary(n => n.Id, _ => new List<Edge>());
        int edgeId = 1;

        void AddBidirectional(int from, int to, double lengthMeters, double elevDelta, TrailClass trailClass, bool exposed)
        {
            double slope = lengthMeters > 0 ? elevDelta / lengthMeters : 0.0;

            adj[from].Add(new Edge
            {
                Id = edgeId++,
                FromNodeId = from,
                ToNodeId = to,
                LengthMeters = lengthMeters,
                ElevationDeltaMeters = elevDelta,
                Slope = slope,
                TrailClass = trailClass,
                IsExposedRidge = exposed
            });

            adj[to].Add(new Edge
            {
                Id = edgeId++,
                FromNodeId = to,
                ToNodeId = from,
                LengthMeters = lengthMeters,
                ElevationDeltaMeters = -elevDelta,
                Slope = -slope,
                TrailClass = trailClass,
                IsExposedRidge = exposed
            });
        }

        AddBidirectional(1, 3, 2400, 140, TrailClass.TrackOrPaved, false);
        AddBidirectional(1, 2, 3200, 110, TrailClass.ForestPathBelow1800m, false);
        AddBidirectional(3, 4, 1500, 270, TrailClass.ForestPathBelow1800m, false);
        AddBidirectional(3, 6, 2200, 310, TrailClass.ForestPathBelow1800m, false);
        AddBidirectional(2, 5, 5800, 890, TrailClass.RockyOrRidgeAbove1800m, true);
        AddBidirectional(4, 9, 3400, 128, TrailClass.RockyOrRidgeAbove1800m, true);
        AddBidirectional(6, 7, 3100, 150, TrailClass.ForestPathBelow1800m, false);
        AddBidirectional(9, 7, 2100, 62, TrailClass.RockyOrRidgeAbove1800m, true);
        AddBidirectional(6, 5, 4600, 550, TrailClass.RockyOrRidgeAbove1800m, true);
        AddBidirectional(5, 8, 2900, 480, TrailClass.DemandingAlpine, true);
        AddBidirectional(7, 8, 6500, 880, TrailClass.DemandingAlpine, true);

        return (nodesById, adj);
    }

    // Еталон с пълно изчерпателно търсене (Brute-Force DFS) по всички прости пътища
   // Еталон с пълно изчерпателно търсене (Brute-Force DFS) по сегменти между ключови точки
    private static (bool Found, double MinTime, double MinEffortAtTimeLimit) BruteForceReference(
        Dictionary<int, Node> nodesById,
        Dictionary<int, List<Edge>> adj,
        WeatherData weather,
        int startId,
        int endId,
        List<int> mandatoryIds,
        double maxDifficulty,
        double maxTimeMinutes)
    {
        var reqDistinct = mandatoryIds.Distinct().ToList();
        var waypoints = new List<int> { startId };
        waypoints.AddRange(reqDistinct);
        waypoints.Add(endId);

        int nWaypoints = waypoints.Count;
        var bestSegTime = new double[nWaypoints, nWaypoints];
        var bestSegEffort = new double[nWaypoints, nWaypoints];

        for (int i = 0; i < nWaypoints; i++)
        {
            for (int j = 0; j < nWaypoints; j++)
            {
                bestSegTime[i, j] = double.PositiveInfinity;
                bestSegEffort[i, j] = double.PositiveInfinity;
            }
        }

        // За всяка двойка ключови точки намираме всички прости пътища при m.DifficultyIndex <= maxDifficulty
        for (int i = 0; i < nWaypoints; i++)
        {
            int src = waypoints[i];
            var visited = new HashSet<int> { src };

            void SegmentDfs(int curr, int targetWayIdx, double accTime, double accEffort)
            {
                if (curr == waypoints[targetWayIdx])
                {
                    if (accTime < bestSegTime[i, targetWayIdx])
                    {
                        bestSegTime[i, targetWayIdx] = accTime;
                        bestSegEffort[i, targetWayIdx] = accEffort;
                    }
                    return;
                }

                if (!adj.TryGetValue(curr, out var edges))
                {
                    return;
                }

                foreach (var edge in edges)
                {
                    if (visited.Contains(edge.ToNodeId))
                    {
                        continue;
                    }

                    var m = RouteEvaluator.EvaluateEdgeMetrics(edge, weather);
                    if (m.DifficultyIndex > maxDifficulty)
                    {
                        continue;
                    }

                    visited.Add(edge.ToNodeId);
                    SegmentDfs(edge.ToNodeId, targetWayIdx, accTime + m.TimeMinutes, accEffort + m.EffortWeight);
                    visited.Remove(edge.ToNodeId);
                }
            }

            for (int j = 0; j < nWaypoints; j++)
            {
                if (i != j)
                {
                    SegmentDfs(src, j, 0.0, 0.0);
                }
            }
        }

        int mCount = reqDistinct.Count;
        var usedReq = new bool[mCount];
        double bestUnconstrainedTime = double.PositiveInfinity;
        double bestEffortWithinLimit = double.PositiveInfinity;
        bool foundWithinLimit = false;

        void PermuteWaypoints(int currWayIdx, int pickedCount, double accTime, double accEffort)
        {
            if (pickedCount == mCount)
            {
                double segToEndTime = bestSegTime[currWayIdx, nWaypoints - 1];
                double segToEndEffort = bestSegEffort[currWayIdx, nWaypoints - 1];
                if (double.IsInfinity(segToEndTime))
                {
                    return;
                }

                double totalTime = accTime + segToEndTime;
                double totalEffort = accEffort + segToEndEffort;

                if (totalTime < bestUnconstrainedTime)
                {
                    bestUnconstrainedTime = totalTime;
                }

                if (totalTime <= maxTimeMinutes)
                {
                    foundWithinLimit = true;
                    if (totalEffort < bestEffortWithinLimit)
                    {
                        bestEffortWithinLimit = totalEffort;
                    }
                }
                return;
            }

            for (int m = 0; m < mCount; m++)
            {
                if (usedReq[m])
                {
                    continue;
                }

                int nextWayIdx = m + 1;
                double stepTime = bestSegTime[currWayIdx, nextWayIdx];
                double stepEffort = bestSegEffort[currWayIdx, nextWayIdx];
                if (double.IsInfinity(stepTime))
                {
                    continue;
                }

                usedReq[m] = true;
                PermuteWaypoints(nextWayIdx, pickedCount + 1, accTime + stepTime, accEffort + stepEffort);
                usedReq[m] = false;
            }
        }

        PermuteWaypoints(0, 0, 0.0, 0.0);
        return (foundWithinLimit, bestUnconstrainedTime, bestEffortWithinLimit);
    }

    [Fact]
    public void RouteEvaluator_NaismithAndMeteo_CalculateExpectedValues()
    {
        double naismith = RouteEvaluator.CalculateNaismithMinutes(5000, 300);
        // 5 км при 5 км/ч = 60 мин + 300м изкачване (3 * 10 мин) = 90 мин
        Assert.Equal(90.0, naismith, precision: 6);

        double kMeteoIce = RouteEvaluator.CalculateMeteoCoefficient(
            precipitation: 2.0,
            windSpeed: 12.0,
            temperature: -2.0,
            isAbove1800m: true);

        // 1.0 + 0.04*2.0 + 0.06*(12-8) + 0.20*1.0 = 1.52
        Assert.Equal(1.52, kMeteoIce, precision: 6);
    }

    [Fact]
    public void ModeA_MatchesBruteForceMinTime_AndReportsTimeLimitExceeded()
    {
        var (nodes, adj) = BuildNineNodeTestGraph();
        var weather = new WeatherData(0.0, 4.0, 12.0, false, string.Empty);
        var mandatory = new List<int> { 4, 5 };

        var okRequest = new RouteRequest(
            StartNodeId: 1,
            EndNodeId: 8,
            MandatoryNodeIds: mandatory,
            MaxTimeMinutes: 600.0,
            MaxDifficultyIndex: 9.5,
            Mode: OptimizationMode.ModeA_MinTime);

        var modeA = new ModeARoutePlanner();
        var result = modeA.PlanMinTimeRoute(nodes, adj, weather, okRequest);
        var reference = BruteForceReference(nodes, adj, weather, 1, 8, mandatory, 9.5, 600.0);

        Assert.True(result.IsSuccess);
        Assert.Equal(reference.MinTime, result.TotalTimeMinutes, precision: 4);

        var tightRequest = okRequest with { MaxTimeMinutes = 50.0 };
        var tightResult = modeA.PlanMinTimeRoute(nodes, adj, weather, tightRequest);

        Assert.False(tightResult.IsSuccess);
        Assert.Equal("TIME_LIMIT_EXCEEDED", tightResult.ErrorCode);
        Assert.NotNull(tightResult.MinPossibleTimeMinutes);
        Assert.Equal(reference.MinTime, tightResult.MinPossibleTimeMinutes!.Value, precision: 4);
    }

    [Fact]
    public void ModeB_MatchesBruteForceMinEffortWithinTimeLimit()
    {
        var (nodes, adj) = BuildNineNodeTestGraph();
        var weather = new WeatherData(0.0, 5.0, 10.0, false, string.Empty);
        var mandatory = new List<int> { 6 };

        var modeA = new ModeARoutePlanner();
        var minTimeRes = modeA.PlanMinTimeRoute(
            nodes,
            adj,
            weather,
            new RouteRequest(1, 5, mandatory, 600.0, 9.5, OptimizationMode.ModeA_MinTime));

        Assert.True(minTimeRes.IsSuccess);
        double generousTimeLimit = minTimeRes.TotalTimeMinutes * 1.45;

        var modeB = new ModeBRoutePlanner();
        var resB = modeB.PlanMinEffortWithinTimeLimit(
            nodes,
            adj,
            weather,
            new RouteRequest(1, 5, mandatory, generousTimeLimit, 9.5, OptimizationMode.ModeB_MinEffort));

        var reference = BruteForceReference(nodes, adj, weather, 1, 5, mandatory, 9.5, generousTimeLimit);

        Assert.True(resB.IsSuccess);
        Assert.True(reference.Found);
        Assert.True(resB.TotalTimeMinutes <= generousTimeLimit + 1e-6);
        Assert.Equal(reference.MinEffortAtTimeLimit, resB.TotalEffortWeight, precision: 4);
    }
}

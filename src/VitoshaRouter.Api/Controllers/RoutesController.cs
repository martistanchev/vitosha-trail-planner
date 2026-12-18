using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using VitoshaRouter.Application;
using VitoshaRouter.Application.Interfaces;
using VitoshaRouter.Domain;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Api.Controllers;

[ApiController]
[Route("api/routes")]
public sealed class RoutesController(
    IEnumerable<IGraphRepository> graphRepositories,
    IWeatherService weatherService,
    ModeARoutePlanner modeAPlanner,
    ModeBRoutePlanner modeBPlanner) : ControllerBase
{
    [HttpPost("plan")]
    public async Task<IActionResult> Plan([FromBody] PlanRouteRequest input, CancellationToken cancellationToken)
    {
        var mandatoryNodes = input.MandatoryNodeIds ?? [];
        if (mandatoryNodes.Count > 5 || mandatoryNodes.Distinct().Count() != mandatoryNodes.Count ||
            (input.StartNodeId == input.EndNodeId && mandatoryNodes.Count == 0) ||
            !double.IsFinite(input.MaxTimeMinutes) || input.MaxTimeMinutes is < 15 or > 1440 ||
            !double.IsFinite(input.MaxDifficultyIndex) || input.MaxDifficultyIndex is < 1 or > 10 ||
            !Enum.IsDefined(input.Mode))
        {
            return BadRequest(new ProblemDetails { Title = "Невалидни параметри за маршрута." });
        }

        var graph = graphRepositories.LastOrDefault();
        if (graph is null)
        {
            return Problem("Мрежата от пътеки все още не е заредена.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var nodes = graph.GetNodes();
        if (!nodes.TryGetValue(input.StartNodeId, out var start) || !nodes.ContainsKey(input.EndNodeId) ||
            mandatoryNodes.Any(id => !nodes.ContainsKey(id)))
        {
            return BadRequest(new ProblemDetails { Title = "Непозната начална, крайна или междинна точка." });
        }

        var request = new RouteRequest(input.StartNodeId, input.EndNodeId, mandatoryNodes,
            input.MaxTimeMinutes, input.MaxDifficultyIndex, input.Mode);
        var weather = await weatherService.GetCurrentWeatherAsync(
            start.Latitude, start.Longitude, start.ElevationMeters, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var adjacency = graph.GetAdjacencyList();
        var result = input.Mode == OptimizationMode.ModeA_MinTime
            ? modeAPlanner.PlanMinTimeRoute(nodes, adjacency, weather, request)
            : modeBPlanner.PlanMinEffortWithinTimeLimit(nodes, adjacency, weather, request);

        if (!result.IsSuccess)
        {
            return UnprocessableEntity(result);
        }

        var (distance, elevationGain, profile) = MeasurePath(result.PathNodes);
        return Ok(new
        {
            result.IsSuccess,
            result.TotalTimeMinutes,
            result.TotalEffortWeight,
            result.MaxEdgeDifficulty,
            result.PathNodes,
            result.AppliedWeather,
            DistanceMeters = distance,
            ElevationGainMeters = elevationGain,
            ElevationProfile = profile,
            Warnings = GetWarnings(result.AppliedWeather)
        });
    }

    private static (double Distance, double ElevationGain, List<ElevationPoint> Profile) MeasurePath(List<Node> path)
    {
        double distance = 0;
        double elevationGain = 0;
        var profile = new List<ElevationPoint>(path.Count);
        for (int i = 0; i < path.Count; i++)
        {
            var point = path[i];
            if (i > 0)
            {
                var previous = path[i - 1];
                distance += RouteEvaluator.CalculateHaversineDistance(
                    previous.Latitude, previous.Longitude, point.Latitude, point.Longitude);
                elevationGain += Math.Max(0, point.ElevationMeters - previous.ElevationMeters);
            }
            profile.Add(new ElevationPoint(distance, point.ElevationMeters));
        }

        return (distance, elevationGain, profile);
    }

    private static List<string> GetWarnings(WeatherData weather)
    {
        var warnings = new List<string>();
        if (!string.IsNullOrEmpty(weather.SourceWarning))
        {
            warnings.Add(weather.SourceWarning);
        }
        if (weather.WindSpeedMetersPerSec > 12)
        {
            warnings.Add("Силен вятър.");
        }
        if (weather.PrecipitationMmPerHour > 5)
        {
            warnings.Add("Интензивен валеж.");
        }
        if (weather.TemperatureCelsius <= 0 && weather.PrecipitationMmPerHour > 0)
        {
            warnings.Add("Възможно заледяване.");
        }
        return warnings;
    }

    private sealed record ElevationPoint(double DistanceMeters, double ElevationMeters);

    public sealed record PlanRouteRequest(
        [property: JsonRequired] int StartNodeId,
        [property: JsonRequired] int EndNodeId,
        List<int>? MandatoryNodeIds,
        [property: JsonRequired] double MaxTimeMinutes,
        [property: JsonRequired] double MaxDifficultyIndex,
        [property: JsonRequired] OptimizationMode Mode);
}

using Microsoft.AspNetCore.Mvc;
using VitoshaRouter.Application.Interfaces;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Api.Controllers;

[ApiController]
[Route("api/weather")]
public sealed class WeatherController(IWeatherService weatherService) : ControllerBase
{
    [HttpGet("current")]
    public async Task<ActionResult<WeatherData>> GetCurrent(
        [FromQuery] double latitude = 42.58,
        [FromQuery] double longitude = 23.29,
        [FromQuery] double elevationMeters = 1600,
        CancellationToken cancellationToken = default)
    {
        if (!double.IsFinite(latitude) || latitude is < -90 or > 90 ||
            !double.IsFinite(longitude) || longitude is < -180 or > 180 ||
            !double.IsFinite(elevationMeters))
        {
            return BadRequest(new ProblemDetails { Title = "Невалидни координати или надморска височина." });
        }

        return await weatherService.GetCurrentWeatherAsync(latitude, longitude, elevationMeters, cancellationToken);
    }
}

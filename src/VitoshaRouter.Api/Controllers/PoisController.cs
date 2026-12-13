using Microsoft.AspNetCore.Mvc;
using VitoshaRouter.Application.Interfaces;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Api.Controllers;

[ApiController]
[Route("api/pois")]
public sealed class PoisController(IEnumerable<IGraphRepository> graphRepositories) : ControllerBase
{
    private static readonly HashSet<string> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        "hut", "peak", "shelter", "fountain", "landmark"
    };

    [HttpGet]
    public ActionResult<IEnumerable<PointOfInterest>> Get([FromQuery] string? category = null)
    {
        if (category is not null && !Categories.Contains(category))
        {
            return BadRequest(new ProblemDetails { Title = "Непозната категория туристически обекти." });
        }

        var graph = graphRepositories.LastOrDefault();
        if (graph is null)
        {
            return Problem("Мрежата от пътеки все още не е заредена.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var points = graph.GetPointsOfInterest();
        return Ok(category is null
            ? points
            : points.Where(point => string.Equals(point.Category, category, StringComparison.OrdinalIgnoreCase)));
    }
}

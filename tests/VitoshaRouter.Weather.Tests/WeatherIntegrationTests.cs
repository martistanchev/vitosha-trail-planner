using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VitoshaRouter.Api.Controllers;
using VitoshaRouter.Application;
using VitoshaRouter.Application.Interfaces;
using VitoshaRouter.Domain.Models;
using VitoshaRouter.Infrastructure.Weather;

namespace VitoshaRouter.Weather.Tests;

public sealed class WeatherIntegrationTests : IDisposable
{
    private readonly DirectoryInfo cacheDirectory = Directory.CreateTempSubdirectory();
    private readonly TestClock clock = new(new DateTimeOffset(2026, 12, 13, 12, 30, 0, TimeSpan.Zero));

    [Fact]
    public async Task FreshForecastIsPersistedInSqliteAndReusedWithinItsZone()
    {
        using var forecast = new ForecastHandler((request, _) =>
        {
            Assert.Contains("wind_speed_unit=ms", request.RequestUri!.Query);
            Assert.Contains("elevation=1600", request.RequestUri.Query);
            return Task.FromResult(SuccessfulForecast());
        });
        using var client = CreateClient(forecast);
        var first = await CreateService(client).GetCurrentWeatherAsync(42.58, 23.29, 1650);

        using var unavailable = new ForecastHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var secondClient = CreateClient(unavailable);
        clock.UtcNow = clock.UtcNow.AddMinutes(59);
        var cached = await CreateService(secondClient).GetCurrentWeatherAsync(42.58, 23.29, 1700);

        Assert.Equal(new WeatherData(2, 9, -3, false), first);
        Assert.Equal(first, cached);
        Assert.Equal(1, forecast.Requests);
        Assert.Equal(0, unavailable.Requests);
    }

    [Fact]
    public async Task ExpiredForecastIsMarkedAsFallbackWhenOpenMeteoReturns503()
    {
        using var forecast = new ForecastHandler((_, _) => Task.FromResult(SuccessfulForecast()));
        using var client = CreateClient(forecast);
        await CreateService(client).GetCurrentWeatherAsync(42.58, 23.29, 1600);

        clock.UtcNow = clock.UtcNow.AddMinutes(60);
        using var unavailable = new ForecastHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var secondClient = CreateClient(unavailable);
        var fallback = await CreateService(secondClient).GetCurrentWeatherAsync(42.58, 23.29, 1600);

        Assert.Equal(1, unavailable.Requests);
        Assert.True(fallback.IsFromFallbackCache);
        Assert.Equal(9, fallback.WindSpeedMetersPerSec);
        Assert.NotEmpty(fallback.SourceWarning);
    }

    [Fact]
    public async Task ForecastTimeoutWithNoCachedDataReturnsSeasonalFallback()
    {
        using var handler = new ForecastHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var client = CreateClient(handler);
        client.Timeout = TimeSpan.FromMilliseconds(50);

        var fallback = await CreateService(client).GetCurrentWeatherAsync(42.58, 23.29, 2100);

        Assert.True(fallback.IsFromFallbackCache);
        Assert.NotEmpty(fallback.SourceWarning);
    }

    [Theory]
    [InlineData(OptimizationMode.ModeA_MinTime)]
    [InlineData(OptimizationMode.ModeB_MinEffort)]
    public async Task RouteControllerUsesExistingPlannerAndIncludesFallbackWarning(OptimizationMode mode)
    {
        using var handler = new ForecastHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var client = CreateClient(handler);
        var controller = new RoutesController([new TestGraph()], CreateService(client),
            new ModeARoutePlanner(), new ModeBRoutePlanner());

        var result = await controller.Plan(
            new RoutesController.PlanRouteRequest(1, 2, [], 60, 10, mode), CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var body = JsonSerializer.SerializeToElement(ok.Value, JsonSerializerOptions.Web);
        Assert.True(body.GetProperty("isSuccess").GetBoolean());
        Assert.Equal(2, body.GetProperty("pathNodes").GetArrayLength());
        Assert.True(body.GetProperty("appliedWeather").GetProperty("isFromFallbackCache").GetBoolean());
        Assert.NotEmpty(body.GetProperty("warnings").EnumerateArray());
    }

    [Fact]
    public async Task InvalidForecastDoesNotSupplyZeroForMissingMeasurements()
    {
        using var handler = new ForecastHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") }));
        using var client = CreateClient(handler);

        var weather = await CreateService(client).GetCurrentWeatherAsync(42.58, 23.29, 1600);

        Assert.True(weather.IsFromFallbackCache);
        Assert.NotEmpty(weather.SourceWarning);
    }

    private CachedWeatherService CreateService(HttpClient client)
    {
        var options = Options.Create(new WeatherOptions { CachePath = Path.Combine(cacheDirectory.FullName, "weather.db") });
        return new CachedWeatherService(client, new SqliteWeatherCache(options), options, clock,
            NullLogger<CachedWeatherService>.Instance);
    }

    private HttpResponseMessage SuccessfulForecast()
    {
        var now = clock.UtcNow.ToUnixTimeSeconds();
        var json = $$"""
            {
              "hourly": {
                "time": [{{now - 1800}}, {{now + 1800}}],
                "precipitation": [2, 5],
                "wind_speed_10m": [9, 15],
                "temperature_2m": [-3, 2]
              }
            }
            """;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
    }

    private static HttpClient CreateClient(HttpMessageHandler handler) =>
        new(handler, disposeHandler: false) { BaseAddress = new Uri("https://api.open-meteo.com/v1/") };

    public void Dispose() => cacheDirectory.Delete(recursive: true);

    private sealed class TestClock(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class ForecastHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return respond(request, cancellationToken);
        }
    }

    private sealed class TestGraph : IGraphRepository
    {
        public IReadOnlyDictionary<int, Node> GetNodes() => new Dictionary<int, Node>
        {
            [1] = new() { Id = 1, Latitude = 42.58, Longitude = 23.29, ElevationMeters = 1600 },
            [2] = new() { Id = 2, Latitude = 42.581, Longitude = 23.29, ElevationMeters = 1610 }
        };

        public IReadOnlyDictionary<int, List<Edge>> GetAdjacencyList() => new Dictionary<int, List<Edge>>
        {
            [1] = [new Edge { FromNodeId = 1, ToNodeId = 2, LengthMeters = 111, ElevationDeltaMeters = 10 }]
        };

        public IReadOnlyList<PointOfInterest> GetPointsOfInterest() => [];
    }
}

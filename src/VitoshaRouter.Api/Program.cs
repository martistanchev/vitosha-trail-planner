using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using VitoshaRouter.Application;
using VitoshaRouter.Application.Interfaces;
using VitoshaRouter.Domain.Models;
using VitoshaRouter.Infrastructure.Data;
using VitoshaRouter.Infrastructure.Import;
using VitoshaRouter.Infrastructure.Weather;

if (args.Contains("--import-data", StringComparer.OrdinalIgnoreCase))
{
    VitoshaImportReport report = await VitoshaImportRunner.RunAsync(Directory.GetCurrentDirectory());
    ImportSummary s = report.Summary;

    Console.WriteLine($"Raw graph: {s.RawVertexCount} vertices, {s.RawSegmentCount} segments, {s.RawPoiCount} POIs");
    Console.WriteLine($"SCC graph: {s.SccNodeCount} nodes, {s.SccEdgeCount} directed edges");
    Console.WriteLine($"Snapped POIs: {s.SnappedPoiCount} kept ({s.DroppedPoiCount} dropped > 100 m, {s.DeduplicatedPoiCount} deduplicated)");
    Console.WriteLine($"Categories: {string.Join(", ", report.PoiCountByCategory.Select(kv => $"{kv.Key}={kv.Value}"))}");
    Console.WriteLine($"Elevation: {report.MinElevationMeters:F1} m .. {report.MaxElevationMeters:F1} m");
    Console.WriteLine($"Edge bounds: max length = {report.MaxEdgeLengthMeters:F2} m, max |slope| = {report.MaxAbsSlope:F3}");
    Console.WriteLine($"Saved DB: {report.DatabasePath}");
    return;
}

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<OptimizationMode>()));
builder.Services.AddOptions<WeatherOptions>()
    .BindConfiguration("Weather")
    .Validate(options => options.TimeoutMs > 0 && options.CacheTtlMinutes > 0 &&
        !string.IsNullOrWhiteSpace(options.CachePath), "Invalid Weather configuration.")
    .ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SqliteWeatherCache>();
builder.Services.AddHttpClient<IWeatherService, CachedWeatherService>((services, client) =>
{
    client.BaseAddress = new Uri("https://api.open-meteo.com/v1/");
    client.Timeout = TimeSpan.FromMilliseconds(services.GetRequiredService<IOptions<WeatherOptions>>().Value.TimeoutMs);
});
builder.Services.AddSingleton<IGraphRepository>(services =>
{
    IConfiguration configuration = services.GetRequiredService<IConfiguration>();
    IHostEnvironment environment = services.GetRequiredService<IHostEnvironment>();

    string connectionString = configuration.GetConnectionString("VitoshaDb")
        ?? throw new InvalidOperationException("Missing connection string 'VitoshaDb'.");

    string dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;
    string databasePath = Path.IsPathRooted(dataSource)
        ? dataSource
        : Path.GetFullPath(dataSource, environment.ContentRootPath);

    return new SqliteGraphRepository(databasePath);
});
builder.Services.AddSingleton<ModeARoutePlanner>();
builder.Services.AddSingleton<ModeBRoutePlanner>();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

app.Services.GetRequiredService<IGraphRepository>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (app.Configuration.GetValue("HttpsRedirection:Enabled", true))
{
    app.UseHttpsRedirection();
}

if (Directory.Exists(app.Environment.WebRootPath))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

app.UseAuthorization();

app.MapControllers();

app.Run();

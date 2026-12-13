using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using VitoshaRouter.Application;
using VitoshaRouter.Application.Interfaces;
using VitoshaRouter.Domain.Models;
using VitoshaRouter.Infrastructure.Weather;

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
builder.Services.AddSingleton<ModeARoutePlanner>();
builder.Services.AddSingleton<ModeBRoutePlanner>();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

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

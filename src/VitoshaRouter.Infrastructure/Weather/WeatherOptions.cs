namespace VitoshaRouter.Infrastructure.Weather;

public sealed class WeatherOptions
{
    public int TimeoutMs { get; init; } = 2_000;
    public int CacheTtlMinutes { get; init; } = 60;
    public string CachePath { get; init; } = "data/weather-cache.db";
}

namespace VitoshaRouter.Domain.Models;

public class WeatherCacheEntry
{
    public int Id { get; set; }
    public string ZoneKey { get; set; } = string.Empty;
    public double PrecipitationMmPerHour { get; set; }
    public double WindSpeedMetersPerSec { get; set; }
    public double TemperatureCelsius { get; set; }
    public DateTime FetchedAtUtc { get; set; }
}

using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Infrastructure.Weather;

public sealed class SqliteWeatherCache(IOptions<WeatherOptions> options)
{
    private readonly string databasePath = Path.GetFullPath(options.Value.CachePath);

    internal async Task<(WeatherData Data, DateTimeOffset FetchedAtUtc)?> ReadAsync(
        string zone, CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await EnsureTableAsync(connection, cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT PrecipitationMmPerHour, WindSpeedMetersPerSec, TemperatureCelsius, FetchedAtUtc
            FROM WeatherCache
            WHERE ZoneKey = $zone;
            """;
        command.Parameters.AddWithValue("$zone", zone);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var weather = new WeatherData(reader.GetDouble(0), reader.GetDouble(1), reader.GetDouble(2), false);
        var fetchedAt = DateTimeOffset.ParseExact(reader.GetString(3), "O", CultureInfo.InvariantCulture);
        return (weather, fetchedAt);
    }

    internal async Task WriteAsync(
        string zone, WeatherData weather, DateTimeOffset fetchedAtUtc, CancellationToken cancellationToken)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await EnsureTableAsync(connection, cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO WeatherCache (
                ZoneKey, PrecipitationMmPerHour, WindSpeedMetersPerSec, TemperatureCelsius, FetchedAtUtc
            )
            VALUES ($zone, $precipitation, $windSpeed, $temperature, $fetchedAt)
            ON CONFLICT(ZoneKey) DO UPDATE SET
                PrecipitationMmPerHour = excluded.PrecipitationMmPerHour,
                WindSpeedMetersPerSec = excluded.WindSpeedMetersPerSec,
                TemperatureCelsius = excluded.TemperatureCelsius,
                FetchedAtUtc = excluded.FetchedAtUtc
            WHERE excluded.FetchedAtUtc >= WeatherCache.FetchedAtUtc;
            """;
        command.Parameters.AddWithValue("$zone", zone);
        command.Parameters.AddWithValue("$precipitation", weather.PrecipitationMmPerHour);
        command.Parameters.AddWithValue("$windSpeed", weather.WindSpeedMetersPerSec);
        command.Parameters.AddWithValue("$temperature", weather.TemperatureCelsius);
        command.Parameters.AddWithValue("$fetchedAt", fetchedAtUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private SqliteConnection CreateConnection()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            DefaultTimeout = 1,
            Pooling = false
        };
        return new SqliteConnection(connectionString.ToString());
    }

    private static async Task EnsureTableAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS WeatherCache (
                Id INTEGER PRIMARY KEY,
                ZoneKey TEXT NOT NULL UNIQUE,
                PrecipitationMmPerHour REAL NOT NULL,
                WindSpeedMetersPerSec REAL NOT NULL,
                TemperatureCelsius REAL NOT NULL,
                FetchedAtUtc TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

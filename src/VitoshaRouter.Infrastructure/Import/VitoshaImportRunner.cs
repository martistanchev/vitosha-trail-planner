using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VitoshaRouter.Infrastructure.Data;

namespace VitoshaRouter.Infrastructure.Import;

public sealed record VitoshaImportReport(
    ImportSummary Summary,
    Dictionary<string, int> PoiCountByCategory,
    double MinElevationMeters,
    double MaxElevationMeters,
    double MaxEdgeLengthMeters,
    double MaxAbsSlope,
    string DatabasePath);

public static class VitoshaImportRunner
{
    public static async Task<VitoshaImportReport> RunAsync(string startDirectory, CancellationToken ct = default)
    {
        string dataDir = FindDataDirectory(startDirectory);
        string geoJsonPath = Path.Combine(dataDir, "vitosha-osm.geojson");
        string exclusionsPath = Path.Combine(dataDir, "poi-exclusions.json");
        string trailheadsPath = Path.Combine(dataDir, "trailheads.json");
        string cachePath = Path.Combine(dataDir, "elevation-cache.json");
        string dbPath = Path.Combine(dataDir, "vitosha.db");
        string tempDbPath = $"{dbPath}.tmp";

        if (File.Exists(tempDbPath))
        {
            File.Delete(tempDbPath);
        }

        string connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = tempDbPath,
            Pooling = false
        }.ToString();

        var options = new DbContextOptionsBuilder<VitoshaDbContext>()
            .UseSqlite(connectionString)
            .Options;

        VitoshaImportReport report;
        try
        {
            await using (var db = new VitoshaDbContext(options))
            {
                using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                var elevationClient = new OpenMeteoElevationClient(httpClient, cachePath);
                var importer = new VitoshaDataImporter(db, elevationClient);

                ImportSummary summary = await importer.RunFullImportAsync(
                    geoJsonPath, exclusionsPath, trailheadsPath, ct);

                Dictionary<string, int> byCategory = await db.PointsOfInterest
                    .GroupBy(p => p.Category)
                    .Select(g => new { Category = g.Key, Count = g.Count() })
                    .OrderBy(x => x.Category)
                    .ToDictionaryAsync(x => x.Category, x => x.Count, ct);

                double minEle = await db.Nodes.MinAsync(n => n.ElevationMeters, ct);
                double maxEle = await db.Nodes.MaxAsync(n => n.ElevationMeters, ct);
                double maxLength = await db.Edges.MaxAsync(e => e.LengthMeters, ct);
                double maxAbsSlope = await db.Edges.MaxAsync(e => Math.Abs(e.Slope), ct);

                report = new VitoshaImportReport(
                    summary,
                    byCategory,
                    minEle,
                    maxEle,
                    maxLength,
                    maxAbsSlope,
                    dbPath);
            }

            File.Move(tempDbPath, dbPath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempDbPath))
            {
                File.Delete(tempDbPath);
            }
            throw;
        }

        return report;
    }

    private static string FindDataDirectory(string startDirectory)
    {
        DirectoryInfo? dir = new(startDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "data", "vitosha-osm.geojson");
            if (File.Exists(candidate))
            {
                return Path.Combine(dir.FullName, "data");
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate data/vitosha-osm.geojson.");
    }
}

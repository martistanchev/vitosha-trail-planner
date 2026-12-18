using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VitoshaRouter.Domain.Models;
using VitoshaRouter.Infrastructure.Data;

namespace VitoshaRouter.Tests;

public class VitoshaDbContextTests
{
    private static (SqliteConnection Connection, VitoshaDbContext Context) CreateInMemoryDb()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<VitoshaDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new VitoshaDbContext(options);
        context.Database.EnsureCreated();
        return (connection, context);
    }

    [Fact]
    public void CanPersistAndReadAllFourEntities()
    {
        var (connection, db) = CreateInMemoryDb();
        using (connection)
        using (db)
        {
            db.Nodes.AddRange(
                new Node { Id = 1, OsmId = 1001, Latitude = 42.5829, Longitude = 23.2921, ElevationMeters = 1810 },
                new Node { Id = 2, OsmId = 1002, Latitude = 42.5631, Longitude = 23.2793, ElevationMeters = 2290 });
            db.SaveChanges();

            db.Edges.Add(new Edge
            {
                Id = 1,
                FromNodeId = 1,
                ToNodeId = 2,
                LengthMeters = 95.0,
                ElevationDeltaMeters = 12.5,
                Slope = 12.5 / 95.0,
                TrailClass = TrailClass.RockyOrRidgeAbove1800m,
                IsExposedRidge = true
            });

            db.PointsOfInterest.Add(new PointOfInterest
            {
                Id = 1,
                Name = "Хижа Алеко",
                Category = "hut",
                Latitude = 42.5829,
                Longitude = 23.2921,
                ElevationMeters = 1810,
                NearestNodeId = 1
            });

            db.WeatherCache.Add(new WeatherCacheEntry
            {
                ZoneKey = "VITOSHA_RIDGE",
                PrecipitationMmPerHour = 0.0,
                WindSpeedMetersPerSec = 4.2,
                TemperatureCelsius = 11.5,
                FetchedAtUtc = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc)
            });

            db.SaveChanges();

            Assert.Equal(2, db.Nodes.Count());
            Assert.Equal(TrailClass.RockyOrRidgeAbove1800m, db.Edges.Single().TrailClass);
            Assert.Equal("Хижа Алеко", db.PointsOfInterest.Single().Name);
            Assert.Equal("VITOSHA_RIDGE", db.WeatherCache.Single().ZoneKey);
        }
    }

    [Fact]
    public void EnforcesUniqueNodeOsmId()
    {
        var (connection, db) = CreateInMemoryDb();
        using (connection)
        using (db)
        {
            db.Nodes.Add(new Node { Id = 1, OsmId = 9999, Latitude = 42.58, Longitude = 23.29, ElevationMeters = 1800 });
            db.SaveChanges();

            db.Nodes.Add(new Node { Id = 2, OsmId = 9999, Latitude = 42.59, Longitude = 23.30, ElevationMeters = 1810 });
            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public void EnforcesForeignKeysOnEdges()
    {
        var (connection, db) = CreateInMemoryDb();
        using (connection)
        using (db)
        {
            db.Edges.Add(new Edge
            {
                Id = 1,
                FromNodeId = 999,
                ToNodeId = 1000,
                LengthMeters = 50,
                TrailClass = TrailClass.ForestPathBelow1800m
            });

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }

    [Fact]
    public void EnforcesForeignKeysOnPointsOfInterest()
    {
        var (connection, db) = CreateInMemoryDb();
        using (connection)
        using (db)
        {
            db.PointsOfInterest.Add(new PointOfInterest
            {
                Id = 1,
                Name = "Черни връх",
                Category = "peak",
                Latitude = 42.5631,
                Longitude = 23.2793,
                ElevationMeters = 2290,
                NearestNodeId = 999
            });

            Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        }
    }
}

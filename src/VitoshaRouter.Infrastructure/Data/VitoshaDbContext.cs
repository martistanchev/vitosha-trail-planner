using Microsoft.EntityFrameworkCore;
using VitoshaRouter.Domain.Models;

namespace VitoshaRouter.Infrastructure.Data;

public class VitoshaDbContext : DbContext
{
    public VitoshaDbContext(DbContextOptions<VitoshaDbContext> options) : base(options)
    {
    }

    public DbSet<Node> Nodes => Set<Node>();
    public DbSet<Edge> Edges => Set<Edge>();
    public DbSet<PointOfInterest> PointsOfInterest => Set<PointOfInterest>();
    public DbSet<WeatherCacheEntry> WeatherCache => Set<WeatherCacheEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Node>(entity =>
        {
            entity.ToTable("Nodes");
            entity.HasKey(n => n.Id);
            entity.HasIndex(n => n.OsmId).IsUnique();
            entity.Property(n => n.Latitude).IsRequired();
            entity.Property(n => n.Longitude).IsRequired();
            entity.Property(n => n.ElevationMeters).IsRequired();
        });

        modelBuilder.Entity<Edge>(entity =>
        {
            entity.ToTable("Edges");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.FromNodeId);
            entity.Property(e => e.TrailClass).HasConversion<int>();
            entity.HasOne<Node>()
                .WithMany()
                .HasForeignKey(e => e.FromNodeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Node>()
                .WithMany()
                .HasForeignKey(e => e.ToNodeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PointOfInterest>(entity =>
        {
            entity.ToTable("PointsOfInterest");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Name).IsRequired();
            entity.Property(p => p.Category).IsRequired();
            entity.HasIndex(p => p.NearestNodeId);
            entity.HasOne<Node>()
                .WithMany()
                .HasForeignKey(p => p.NearestNodeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WeatherCacheEntry>(entity =>
        {
            entity.ToTable("WeatherCache");
            entity.HasKey(w => w.Id);
            entity.Property(w => w.ZoneKey).IsRequired();
            entity.HasIndex(w => w.ZoneKey);
        });
    }
}

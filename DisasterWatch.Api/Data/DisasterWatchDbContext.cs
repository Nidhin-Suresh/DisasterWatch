
using DisasterWatch.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DisasterWatch.Api.Data;

public class DisasterWatchDbContext : DbContext
{
    public DisasterWatchDbContext(
        DbContextOptions<DisasterWatchDbContext> options)
        : base(options)
    {
    }

    public DbSet<DisasterEvent> DisasterEvents => Set<DisasterEvent>();

    public DbSet<SavedLocation> SavedLocations => Set<SavedLocation>();

    public DbSet<Alert> Alerts => Set<Alert>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<DisasterEvent>()
            .HasIndex(e => new { e.Source, e.ExternalId })
            .IsUnique();

        // A disaster report can point to its canonical event.
        modelBuilder.Entity<DisasterEvent>()
            .HasOne<DisasterEvent>()
            .WithMany()
            .HasForeignKey(e => e.CanonicalEventId)
            .OnDelete(DeleteBehavior.Restrict);

        // Prevent duplicate alerts for the same location and disaster.
        modelBuilder.Entity<Alert>()
            .HasIndex(a => new { a.SavedLocationId, a.DisasterEventId })
            .IsUnique();

        modelBuilder.Entity<Alert>()
            .HasOne(a => a.SavedLocation)
            .WithMany()
            .HasForeignKey(a => a.SavedLocationId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Alert>()
            .HasOne(a => a.DisasterEvent)
            .WithMany()
            .HasForeignKey(a => a.DisasterEventId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

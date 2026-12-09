using DisasterWatch.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DisasterWatch.Api.Data;

public class DisasterWatchDbContext
    : IdentityDbContext<ApplicationUser>
{
    public DisasterWatchDbContext(
        DbContextOptions<DisasterWatchDbContext> options)
        : base(options)
    {
    }

    public DbSet<DisasterEvent> DisasterEvents
        => Set<DisasterEvent>();

    public DbSet<SavedLocation> SavedLocations
        => Set<SavedLocation>();

    public DbSet<Alert> Alerts
        => Set<Alert>();

    public DbSet<RefreshToken> RefreshTokens
        => Set<RefreshToken>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Prevent duplicate disaster reports.
        modelBuilder.Entity<DisasterEvent>()
            .HasIndex(e => new { e.Source, e.ExternalId })
            .IsUnique();

        // Canonical disaster event relationship.
        modelBuilder.Entity<DisasterEvent>()
            .HasOne<DisasterEvent>()
            .WithMany()
            .HasForeignKey(e => e.CanonicalEventId)
            .OnDelete(DeleteBehavior.Restrict);

        // Saved location ownership.
        modelBuilder.Entity<SavedLocation>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Prevent duplicate alerts.
        modelBuilder.Entity<Alert>()
            .HasIndex(a => new
            {
                a.SavedLocationId,
                a.DisasterEventId
            })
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

        // Refresh token configuration.
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(t => t.Id);

            entity.Property(t => t.TokenHash)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(t => t.FamilyId)
                .IsRequired()
                .HasMaxLength(64);

            entity.Property(t => t.SecurityStamp)
                .IsRequired();

            entity.Property(t => t.ReplacedByTokenHash)
                .HasMaxLength(64);

            entity.HasIndex(t => t.TokenHash)
                .IsUnique();

            entity.HasIndex(t => t.UserId);

            entity.HasIndex(t => t.FamilyId);

            entity.HasIndex(t => t.ExpiresAt);

            entity.Property(t => t.RevokedAt)
                .IsConcurrencyToken();

            entity.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
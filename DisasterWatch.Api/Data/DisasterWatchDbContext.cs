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

    public DbSet<DisasterEvent> DisasterEvents =>
        Set<DisasterEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<DisasterEvent>()
            .HasIndex(e => new { e.Source, e.ExternalId })
            .IsUnique();
    }
}

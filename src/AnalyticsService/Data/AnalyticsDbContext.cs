using AnalyticsService.Models;
using Microsoft.EntityFrameworkCore;

namespace AnalyticsService.Data;

public class AnalyticsDbContext(DbContextOptions<AnalyticsDbContext> options) : DbContext(options)
{
    public DbSet<ClickEvent> ClickEvents => Set<ClickEvent>();
    public DbSet<LinkStats> LinkStats => Set<LinkStats>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("analytics");

        modelBuilder.Entity<ClickEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ShortCode);
            e.HasIndex(x => x.ClickedAt);
            e.Property(x => x.ShortCode).HasMaxLength(20);
        });

        modelBuilder.Entity<LinkStats>(e =>
        {
            e.HasKey(x => x.ShortCode);
            e.Property(x => x.ShortCode).HasMaxLength(20);
        });
    }
}

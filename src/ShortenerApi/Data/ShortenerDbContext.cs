using Microsoft.EntityFrameworkCore;
using ShortenerApi.Models;

namespace ShortenerApi.Data;

public class ShortenerDbContext(DbContextOptions<ShortenerDbContext> options) : DbContext(options)
{
    public DbSet<ShortLink> ShortLinks => Set<ShortLink>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("shortener");

        modelBuilder.Entity<ShortLink>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.OriginalUrl).HasMaxLength(2048);
        });
    }
}

using Dwarf3MediaManager.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Dwarf3MediaManager.Core.Catalog;

public class Dwarf3DbContext(DbContextOptions<Dwarf3DbContext> options) : DbContext(options)
{
    public DbSet<Session> Sessions => Set<Session>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Session>(entity =>
        {
            entity.HasIndex(s => s.DedupKey).IsUnique();
            entity.Property(s => s.Camera).HasConversion<string>();
            entity.Property(s => s.ImportStatus).HasConversion<string>();
        });
    }
}

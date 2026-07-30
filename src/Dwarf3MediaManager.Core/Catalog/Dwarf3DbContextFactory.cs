using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Dwarf3MediaManager.Core.Catalog;

/// <summary>Used only by the `dotnet ef migrations` CLI at design time — the app itself builds options with the real destination-folder path.</summary>
public class Dwarf3DbContextFactory : IDesignTimeDbContextFactory<Dwarf3DbContext>
{
    public Dwarf3DbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<Dwarf3DbContext>()
            .UseSqlite("Data Source=design-time-catalog.db")
            .Options;
        return new Dwarf3DbContext(options);
    }
}

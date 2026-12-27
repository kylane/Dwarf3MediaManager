using Dwarf3MediaManager.Core.Catalog;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dwarf3MediaManager.Core.Tests;

/// <summary>A throwaway album folder with a migrated catalog.</summary>
public sealed class TempAlbum : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dwarf3-test-").FullName;

    public TempAlbum()
    {
        AlbumPath = Directory.CreateDirectory(Path.Combine(_root, "album")).FullName;
        DevicePath = Directory.CreateDirectory(Path.Combine(_root, "device")).FullName;

        var options = CatalogRepository.CreateOptions(AlbumPath);
        using var db = new Dwarf3DbContext(options);
        db.Database.Migrate();
        Repository = new CatalogRepository(options);
    }

    public string AlbumPath { get; }
    public string DevicePath { get; }
    public CatalogRepository Repository { get; }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }
}

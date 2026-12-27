using Dwarf3MediaManager.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Dwarf3MediaManager.Core.Catalog;

/// <summary>Creates a short-lived Dwarf3DbContext per call — safe to hold as a long-lived singleton in the app.</summary>
public class CatalogRepository(DbContextOptions<Dwarf3DbContext> options)
{
    public async Task<bool> ExistsByDedupKeyAsync(string dedupKey, CancellationToken ct = default)
    {
        await using var db = new Dwarf3DbContext(options);
        return await db.Sessions.AnyAsync(s => s.DedupKey == dedupKey, ct);
    }

    public async Task<HashSet<string>> GetAllDedupKeysAsync(CancellationToken ct = default)
    {
        await using var db = new Dwarf3DbContext(options);
        var keys = await db.Sessions.Select(s => s.DedupKey).ToListAsync(ct);
        return keys.ToHashSet();
    }

    public async Task UpsertSessionAsync(Session session, CancellationToken ct = default)
    {
        await using var db = new Dwarf3DbContext(options);
        var existing = await db.Sessions.FirstOrDefaultAsync(s => s.DedupKey == session.DedupKey, ct);
        if (existing is null)
        {
            db.Sessions.Add(session);
        }
        else
        {
            // Id is the primary key — EF Core refuses to let SetValues change it, so the
            // incoming (unsaved, Id-less) session has to inherit the existing row's Id before
            // its other fields get copied over.
            session.Id = existing.Id;

            // A freshly scanned session knows nothing about what the user set, so carry it over.
            session.Rating = existing.Rating;
            session.TagsRaw = existing.TagsRaw;
            session.HeroImagePath = existing.HeroImagePath;
            db.Entry(existing).CurrentValues.SetValues(session);
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<List<Session>> GetAllSessionsAsync(CancellationToken ct = default)
    {
        await using var db = new Dwarf3DbContext(options);
        return await db.Sessions.OrderByDescending(s => s.CaptureTimestamp).ToListAsync(ct);
    }

    public async Task<Session?> GetSessionByIdAsync(int id, CancellationToken ct = default)
    {
        await using var db = new Dwarf3DbContext(options);
        return await db.Sessions.FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task SetRatingAsync(int sessionId, int rating, CancellationToken ct = default)
    {
        await using var db = new Dwarf3DbContext(options);
        var session = await db.Sessions.FindAsync([sessionId], ct);
        if (session is null)
        {
            return;
        }

        session.Rating = rating;
        await db.SaveChangesAsync(ct);
    }

    public async Task SetTagsAsync(int sessionId, string? tagsRaw, CancellationToken ct = default)
    {
        await using var db = new Dwarf3DbContext(options);
        var session = await db.Sessions.FindAsync([sessionId], ct);
        if (session is null)
        {
            return;
        }

        session.TagsRaw = tagsRaw;
        await db.SaveChangesAsync(ct);
    }

    public async Task SetHeroImageAsync(int sessionId, string? heroImagePath, CancellationToken ct = default)
    {
        await using var db = new Dwarf3DbContext(options);
        var session = await db.Sessions.FindAsync([sessionId], ct);
        if (session is null)
        {
            return;
        }

        session.HeroImagePath = heroImagePath;
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Removes catalog rows by id — used to prune sessions whose folder no longer exists on disk.</summary>
    public async Task DeleteSessionsAsync(IEnumerable<int> sessionIds, CancellationToken ct = default)
    {
        var ids = sessionIds.ToList();
        if (ids.Count == 0)
        {
            return;
        }

        await using var db = new Dwarf3DbContext(options);
        var toRemove = await db.Sessions.Where(s => ids.Contains(s.Id)).ToListAsync(ct);
        db.Sessions.RemoveRange(toRemove);
        await db.SaveChangesAsync(ct);
    }

    public static DbContextOptions<Dwarf3DbContext> CreateOptions(string albumPath)
    {
        var dbPath = Path.Combine(albumPath, "Dwarf3MediaManager.catalog.db");
        return new DbContextOptionsBuilder<Dwarf3DbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;
    }
}

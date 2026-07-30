using Dwarf3MediaManager.Core.Catalog;

namespace Dwarf3MediaManager.Core.Import;

/// <summary>
/// Catalogs any DWARF_RAW_* session folders already sitting in the album path but missing from the
/// catalog DB — e.g. sessions copied there manually before this app existed. No file copy needed,
/// since the folder is already home; this just records it.
/// </summary>
public static class AlbumReconciler
{
    public static async Task<int> ReconcileAsync(string albumPath, CatalogRepository repository, CancellationToken ct = default)
    {
        if (!Directory.Exists(albumPath))
        {
            return 0;
        }

        var scanned = await Dwarf3SessionScanner.ScanAsync(albumPath, ct);
        var existingKeys = await repository.GetAllDedupKeysAsync(ct);
        var untracked = scanned.Where(s => !existingKeys.Contains(s.DedupKey)).ToList();

        foreach (var session in untracked)
        {
            await repository.UpsertSessionAsync(SessionMapper.ToSession(session, session.SourcePath), ct);
        }

        return untracked.Count;
    }
}

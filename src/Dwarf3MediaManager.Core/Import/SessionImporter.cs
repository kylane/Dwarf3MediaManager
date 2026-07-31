using Dwarf3MediaManager.Core.Catalog;
using Dwarf3MediaManager.Core.Models;

namespace Dwarf3MediaManager.Core.Import;

public class SessionImporter(CatalogRepository repository)
{
    /// <summary>Where a scanned session would land in the album — used to check for conflicts before importing.</summary>
    public static string GetDestinationPath(ScannedSession scanned, string albumPath) =>
        Path.Combine(albumPath, scanned.DedupKey);

    /// <summary>
    /// Copies a scanned session's folder tree into the album and upserts it into the catalog.
    /// When <paramref name="deleteSourceAfterImport"/> is true, the source folder on the device is
    /// removed once the copy completes, freeing space during repeated field use.
    /// </summary>
    public async Task ImportAsync(
        ScannedSession scanned,
        string albumPath,
        IProgress<double>? progress = null,
        bool deleteSourceAfterImport = false,
        bool overwriteExisting = false,
        CancellationToken ct = default)
    {
        var destination = GetDestinationPath(scanned, albumPath);
        if (Directory.Exists(destination))
        {
            if (!overwriteExisting)
            {
                // Never silently write into a folder that's already sitting in the album — the
                // dedup key is supposed to be unique, but if it somehow collides, overwriting
                // existing files there would be a real way to lose imported data. Fail loudly
                // unless the caller has explicitly confirmed the overwrite (e.g. via a prompt).
                throw new InvalidOperationException(
                    $"A folder named \"{scanned.DedupKey}\" already exists in the album. Skipping to avoid overwriting it.");
            }

            Directory.Delete(destination, recursive: true);
        }

        await CopyDirectoryAsync(scanned.SourcePath, destination, progress, ct);

        var thumbnailPath = RemapThumbnail(scanned, destination);
        var session = SessionMapper.ToSession(scanned, destination, thumbnailPath);
        await repository.UpsertSessionAsync(session, ct);

        if (deleteSourceAfterImport)
        {
            Directory.Delete(scanned.SourcePath, recursive: true);
        }
    }

    private static string? RemapThumbnail(ScannedSession scanned, string destination)
    {
        if (scanned.ThumbnailPath is null)
        {
            return null;
        }

        var relative = Path.GetRelativePath(scanned.SourcePath, scanned.ThumbnailPath);
        return Path.Combine(destination, relative);
    }

    private static async Task CopyDirectoryAsync(
        string sourceDir,
        string destinationDir,
        IProgress<double>? progress,
        CancellationToken ct)
    {
        var files = Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories).ToList();
        var totalBytes = files.Sum(f => new FileInfo(f).Length);
        long copiedBytes = 0;

        foreach (var sourceFile in files)
        {
            ct.ThrowIfCancellationRequested();

            var relative = Path.GetRelativePath(sourceDir, sourceFile);
            var destFile = Path.Combine(destinationDir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destFile)!);

            await using (var sourceStream = File.OpenRead(sourceFile))
            await using (var destStream = File.Create(destFile))
            {
                await sourceStream.CopyToAsync(destStream, ct);
            }

            copiedBytes += new FileInfo(sourceFile).Length;
            if (totalBytes > 0)
            {
                progress?.Report((double)copiedBytes / totalBytes);
            }
        }

        if (files.Count == 0)
        {
            Directory.CreateDirectory(destinationDir);
            progress?.Report(1.0);
        }
    }
}

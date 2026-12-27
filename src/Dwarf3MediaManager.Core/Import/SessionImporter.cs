using Dwarf3MediaManager.Core.Catalog;
using Dwarf3MediaManager.Core.Models;
using Dwarf3MediaManager.Core.Processing;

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
        var replacing = Directory.Exists(destination);
        if (replacing && !overwriteExisting)
        {
            // Never silently write into a folder that's already sitting in the album — the
            // dedup key is supposed to be unique, but if it somehow collides, overwriting
            // existing files there would be a real way to lose imported data. Fail loudly
            // unless the caller has explicitly confirmed the overwrite (e.g. via a prompt).
            throw new InvalidOperationException(
                $"A folder named \"{scanned.DedupKey}\" already exists in the album. Skipping to avoid overwriting it.");
        }

        if (replacing)
        {
            await ReplaceDirectoryAsync(scanned.SourcePath, destination, progress, ct);
        }
        else
        {
            await CopyDirectoryAsync(scanned.SourcePath, destination, progress, ct);
        }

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

    /// <summary>
    /// Overwrites an album folder without ever leaving it half-written: the new copy (plus anything
    /// the app generated in the old folder) is built beside it and swapped in only once complete.
    /// A failed or cancelled copy leaves the old folder exactly as it was.
    /// </summary>
    private static async Task ReplaceDirectoryAsync(
        string sourceDir,
        string destinationDir,
        IProgress<double>? progress,
        CancellationToken ct)
    {
        // Neither name matches DWARF_RAW_*, so the scanner never catalogs a leftover.
        var parent = Path.GetDirectoryName(destinationDir)!;
        var name = Path.GetFileName(destinationDir);
        var staging = Path.Combine(parent, $".importing-{name}");
        var replaced = Path.Combine(parent, $".replaced-{name}");

        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, recursive: true);
        }

        try
        {
            await CopyDirectoryAsync(sourceDir, staging, progress, ct);

            var generated = Path.Combine(destinationDir, MineralMoonRunner.OutputFolderName);
            if (Directory.Exists(generated))
            {
                await CopyDirectoryAsync(generated, Path.Combine(staging, MineralMoonRunner.OutputFolderName), null, ct);
            }

            Directory.Move(destinationDir, replaced);
            try
            {
                Directory.Move(staging, destinationDir);
            }
            catch
            {
                Directory.Move(replaced, destinationDir);
                throw;
            }
        }
        finally
        {
            TryDelete(staging);
        }

        TryDelete(replaced);
    }

    private static void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover temp folder costs disk space only; it mustn't mask the import's real outcome.
        }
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

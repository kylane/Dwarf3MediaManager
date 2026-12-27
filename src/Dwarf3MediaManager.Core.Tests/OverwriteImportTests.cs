using Dwarf3MediaManager.Core.Import;

namespace Dwarf3MediaManager.Core.Tests;

public sealed class OverwriteImportTests : IDisposable
{
    private const string Key = "DWARF_RAW_TELE_Moon_EXP_0.005_GAIN_0_2026-01-01-00-00-00-000";

    private readonly TempAlbum _album = new();
    private readonly ScannedSession _scanned;
    private readonly string _destination;

    public OverwriteImportTests()
    {
        var source = Path.Combine(_album.DevicePath, Key);
        Write(Path.Combine(source, "a.fits"), "new a");
        Write(Path.Combine(source, "b.fits"), "new b");
        _scanned = new ScannedSession { DedupKey = Key, SourcePath = source };

        _destination = Path.Combine(_album.AlbumPath, Key);
        Write(Path.Combine(_destination, "a.fits"), "old a");
        Write(Path.Combine(_destination, "mineral", "hero.jpg"), "hero");
    }

    public void Dispose() => _album.Dispose();

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private Task Overwrite(IProgress<double>? progress = null, CancellationToken ct = default) =>
        new SessionImporter(_album.Repository).ImportAsync(
            _scanned, _album.AlbumPath, progress, deleteSourceAfterImport: true, overwriteExisting: true, ct);

    private void AssertOldSessionUntouched()
    {
        Assert.Equal("old a", File.ReadAllText(Path.Combine(_destination, "a.fits")));
        Assert.Equal("hero", File.ReadAllText(Path.Combine(_destination, "mineral", "hero.jpg")));
        Assert.True(Directory.Exists(_scanned.SourcePath));
        Assert.Equal([_destination], Directory.GetDirectories(_album.AlbumPath));
    }

    [Fact]
    public async Task Overwrite_replaces_files_and_keeps_mineral_folder()
    {
        await Overwrite();

        Assert.Equal("new a", File.ReadAllText(Path.Combine(_destination, "a.fits")));
        Assert.Equal("new b", File.ReadAllText(Path.Combine(_destination, "b.fits")));
        Assert.Equal("hero", File.ReadAllText(Path.Combine(_destination, "mineral", "hero.jpg")));
        Assert.Equal([_destination], Directory.GetDirectories(_album.AlbumPath));
    }

    [Fact]
    public async Task Cancelled_overwrite_leaves_old_session_untouched()
    {
        using var cancel = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Overwrite(new OnReport(cancel.Cancel), cancel.Token));

        AssertOldSessionUntouched();
    }

    [Fact]
    public async Task Failed_overwrite_leaves_old_session_untouched()
    {
        using (File.Open(Path.Combine(_scanned.SourcePath, "b.fits"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await Assert.ThrowsAsync<IOException>(() => Overwrite());
        }

        AssertOldSessionUntouched();
    }

    /// <summary>Unlike Progress&lt;T&gt;, reports synchronously, so it can interrupt a copy partway.</summary>
    private sealed class OnReport(Action action) : IProgress<double>
    {
        public void Report(double value) => action();
    }
}

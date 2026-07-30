using Dwarf3MediaManager.Core.Models;

namespace Dwarf3MediaManager.Core.Import;

public static class SessionMapper
{
    public static Session ToSession(ScannedSession scanned, string importedPath, string? thumbnailPath = null) => new()
    {
        DedupKey = scanned.DedupKey,
        Camera = scanned.Camera,
        IsMosaic = scanned.IsMosaic,
        TargetName = scanned.TargetName,
        ExposureRaw = scanned.ExposureRaw,
        ExposureSeconds = scanned.ExposureSeconds,
        Gain = scanned.Gain,
        Binning = scanned.Binning,
        IrMode = scanned.IrMode,
        MinTempC = scanned.MinTempC,
        MaxTempC = scanned.MaxTempC,
        Ra = scanned.Ra,
        Dec = scanned.Dec,
        ShotsTaken = scanned.ShotsTaken,
        ShotsStacked = scanned.ShotsStacked,
        ShotsToTake = scanned.ShotsToTake,
        CaptureTimestamp = scanned.CaptureTimestamp,
        SourcePath = scanned.SourcePath,
        ImportedPath = importedPath,
        ThumbnailPath = thumbnailPath ?? scanned.ThumbnailPath,
        RawShotsInfoJson = scanned.RawShotsInfoJson,
        ImportStatus = scanned.ImportStatus,
        ImportedAtUtc = DateTime.UtcNow,
        SizeBytes = scanned.SizeBytes,
    };
}

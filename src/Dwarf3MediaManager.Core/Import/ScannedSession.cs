using Dwarf3MediaManager.Core.Models;

namespace Dwarf3MediaManager.Core.Import;

/// <summary>A session folder found on a device or album path by <see cref="Dwarf3SessionScanner"/>, not yet imported.</summary>
public class ScannedSession
{
    public required string DedupKey { get; set; }
    public Camera Camera { get; set; }
    public bool IsMosaic { get; set; }
    public string? TargetName { get; set; }
    public string? ExposureRaw { get; set; }
    public double? ExposureSeconds { get; set; }
    public int? Gain { get; set; }
    public string? Binning { get; set; }
    public string? IrMode { get; set; }
    public int? MinTempC { get; set; }
    public int? MaxTempC { get; set; }
    public double? Ra { get; set; }
    public double? Dec { get; set; }
    public int? ShotsTaken { get; set; }
    public int? ShotsStacked { get; set; }
    public int? ShotsToTake { get; set; }
    public DateTime? CaptureTimestamp { get; set; }
    public required string SourcePath { get; set; }
    public string? ThumbnailPath { get; set; }
    public string? RawShotsInfoJson { get; set; }
    public ImportStatus ImportStatus { get; set; }
    public long? SizeBytes { get; set; }
}

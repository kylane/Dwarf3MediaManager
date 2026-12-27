namespace Dwarf3MediaManager.Core.Models;

public class Session
{
    public int Id { get; set; }

    /// <summary>The session folder name verbatim — already unique due to its ms-precision timestamp suffix.</summary>
    public required string DedupKey { get; set; }

    public Camera Camera { get; set; }
    public bool IsMosaic { get; set; }

    public string? TargetName { get; set; }

    /// <summary>Verbatim "exp" value from shotsInfo.json (e.g. "5", "1/125") — never force-parsed.</summary>
    public string? ExposureRaw { get; set; }

    /// <summary>Parsed only when ExposureRaw is a plain number.</summary>
    public double? ExposureSeconds { get; set; }

    public int? Gain { get; set; }
    public string? Binning { get; set; }

    /// <summary>Free string: "Astro", "VIS", "Duo-Band", etc.</summary>
    public string? IrMode { get; set; }

    public int? MinTempC { get; set; }
    public int? MaxTempC { get; set; }

    public double? Ra { get; set; }
    public double? Dec { get; set; }

    public int? ShotsTaken { get; set; }
    public int? ShotsStacked { get; set; }
    public int? ShotsToTake { get; set; }

    public DateTime? CaptureTimestamp { get; set; }

    /// <summary>Path on the source drive at import time — informational only, drive letters aren't stable.</summary>
    public required string SourcePath { get; set; }

    public required string ImportedPath { get; set; }

    /// <summary>Resolved thumbnail path under ImportedPath; null only when a session truly has no imagery.</summary>
    public string? ThumbnailPath { get; set; }

    /// <summary>Raw shotsInfo.json text, kept verbatim as insurance against schema gaps.</summary>
    public string? RawShotsInfoJson { get; set; }

    public ImportStatus ImportStatus { get; set; }
    public DateTime ImportedAtUtc { get; set; }
    public long? SizeBytes { get; set; }

    /// <summary>User-set star rating, 0-5. Only meaningful once a session is in the catalog.</summary>
    public int Rating { get; set; }

    /// <summary>User-set free-form tags, stored semicolon-separated (e.g. "favorite;reprocess").</summary>
    public string? TagsRaw { get; set; }

    /// <summary>A processed image (e.g. mineral moon) the user made for this session, shown in place of the telescope's.</summary>
    public string? HeroImagePath { get; set; }

    /// <summary>HeroImagePath, but only while that file is actually on disk.</summary>
    public string? GetExistingHeroImagePath() => File.Exists(HeroImagePath) ? HeroImagePath : null;
}

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dwarf3MediaManager.Core.Models;

namespace Dwarf3MediaManager.Core.Import;

/// <summary>
/// Reads DWARF_RAW_* session folders per the confirmed format in docs/dwarf3-format-notes.md.
/// Works against both a real device root (Astronomy\DWARF_RAW_*) and a folder that already
/// contains session folders directly (e.g. a manually copied sample library like H:\Astro).
/// </summary>
public static partial class Dwarf3SessionScanner
{
    [GeneratedRegex(
        @"^DWARF_RAW_(?<camera>TELE|WIDE)_(?<mosaic>MOSAIC_)?(?<target>.+)_EXP_(?<exp>[^_]+)_GAIN_(?<gain>\d+)_(?<timestamp>\d{4}-\d{2}-\d{2}-\d{2}-\d{2}-\d{2}-\d{3})$")]
    private static partial Regex FolderNameRegex();

    /// <summary>Drive roots that look like a mounted Dwarf3 (an "Astronomy" folder at the drive root).</summary>
    public static IEnumerable<string> DetectDeviceRoots()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || drive.DriveType is not (DriveType.Removable or DriveType.Fixed))
            {
                continue;
            }

            if (Directory.Exists(Path.Combine(drive.RootDirectory.FullName, "Astronomy")))
            {
                yield return drive.RootDirectory.FullName;
            }
        }
    }

    public static string ResolveSessionsRoot(string root)
    {
        var astronomyPath = Path.Combine(root, "Astronomy");
        return Directory.Exists(astronomyPath) ? astronomyPath : root;
    }

    /// <summary>
    /// Folder names (== dedup keys) present at a device root, without the full per-session parse
    /// <see cref="ScanAsync"/> does — just enough to check "is this session still on the device?"
    /// cheaply from the Library tab without re-reading every file on every load.
    /// </summary>
    public static IEnumerable<string> GetDedupKeysOnDevice(string root)
    {
        var sessionsRoot = ResolveSessionsRoot(root);
        if (!Directory.Exists(sessionsRoot))
        {
            yield break;
        }

        foreach (var dir in Directory.EnumerateDirectories(sessionsRoot))
        {
            var folderName = Path.GetFileName(dir);
            if (FolderNameRegex().Match(folderName).Success)
            {
                yield return folderName;
            }
        }
    }

    public static Task<List<ScannedSession>> ScanAsync(string root, CancellationToken ct = default) =>
        Task.Run(async () =>
        {
            var results = new List<ScannedSession>();
            var sessionsRoot = ResolveSessionsRoot(root);
            if (!Directory.Exists(sessionsRoot))
            {
                return results;
            }

            foreach (var dir in Directory.EnumerateDirectories(sessionsRoot))
            {
                ct.ThrowIfCancellationRequested();

                var folderName = Path.GetFileName(dir);
                var match = FolderNameRegex().Match(folderName);
                if (!match.Success)
                {
                    // Unrecognized folder type (Burst, Videos, STARTRAILS, etc.) — skip defensively per docs.
                    continue;
                }

                results.Add(await ParseSessionAsync(dir, folderName, match, ct));
            }

            return results;
        }, ct);

    private static async Task<ScannedSession> ParseSessionAsync(string dir, string folderName, Match match, CancellationToken ct)
    {
        var camera = match.Groups["camera"].Value switch
        {
            "TELE" => Camera.Tele,
            "WIDE" => Camera.Wide,
            _ => Camera.Unknown,
        };

        var session = new ScannedSession
        {
            DedupKey = folderName,
            Camera = camera,
            IsMosaic = match.Groups["mosaic"].Success,
            TargetName = match.Groups["target"].Value,
            ExposureRaw = match.Groups["exp"].Value,
            Gain = int.TryParse(match.Groups["gain"].Value, out var gain) ? gain : null,
            CaptureTimestamp = DateTime.TryParseExact(
                match.Groups["timestamp"].Value, "yyyy-MM-dd-HH-mm-ss-fff",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var ts) ? ts : null,
            SourcePath = dir,
        };

        if (double.TryParse(session.ExposureRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var expSeconds))
        {
            session.ExposureSeconds = expSeconds;
        }

        var shotsInfoPath = Path.Combine(dir, "shotsInfo.json");
        var hasShotsInfo = File.Exists(shotsInfoPath);
        if (hasShotsInfo)
        {
            try
            {
                var json = await File.ReadAllTextAsync(shotsInfoPath, ct);
                session.RawShotsInfoJson = json;
                ApplyShotsInfo(session, json);
            }
            catch
            {
                // Corrupt/unreadable shotsInfo.json — keep folder-name-derived fields, don't fail the whole scan.
            }
        }

        session.ThumbnailPath = ResolveThumbnail(dir);

        bool hasAnyFiles;
        long totalBytes;
        try
        {
            var files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).ToList();
            hasAnyFiles = files.Count > 0;
            totalBytes = files.Sum(f => new FileInfo(f).Length);
        }
        catch (IOException)
        {
            hasAnyFiles = false;
            totalBytes = 0;
        }

        session.SizeBytes = totalBytes;
        var hasStackedThumbnail = File.Exists(Path.Combine(dir, "stacked_thumbnail.jpg"));
        session.ImportStatus = !hasAnyFiles
            ? ImportStatus.NoData
            : hasShotsInfo && hasStackedThumbnail
                ? ImportStatus.Complete
                : ImportStatus.PartiallyCopied;

        return session;
    }

    private static void ApplyShotsInfo(ScannedSession session, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.TryGetProperty("target", out var targetEl) && targetEl.ValueKind == JsonValueKind.String)
        {
            session.TargetName = targetEl.GetString();
        }

        if (root.TryGetProperty("exp", out var expEl))
        {
            session.ExposureRaw = expEl.ValueKind == JsonValueKind.String ? expEl.GetString() : expEl.ToString();
            session.ExposureSeconds =
                double.TryParse(session.ExposureRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var exp)
                    ? exp
                    : null;
        }

        if (root.TryGetProperty("gain", out var gainEl) && gainEl.ValueKind == JsonValueKind.Number)
        {
            session.Gain = gainEl.GetInt32();
        }

        if (root.TryGetProperty("binning", out var binningEl) && binningEl.ValueKind == JsonValueKind.String)
        {
            session.Binning = binningEl.GetString();
        }

        if (root.TryGetProperty("ir", out var irEl) && irEl.ValueKind == JsonValueKind.String)
        {
            session.IrMode = irEl.GetString();
        }

        if (root.TryGetProperty("minTemp", out var minTempEl) && minTempEl.ValueKind == JsonValueKind.Number)
        {
            session.MinTempC = minTempEl.GetInt32();
        }

        if (root.TryGetProperty("maxTemp", out var maxTempEl) && maxTempEl.ValueKind == JsonValueKind.Number)
        {
            session.MaxTempC = maxTempEl.GetInt32();
        }

        if (root.TryGetProperty("RA", out var raEl) && raEl.ValueKind == JsonValueKind.Number)
        {
            session.Ra = raEl.GetDouble();
        }

        if (root.TryGetProperty("DEC", out var decEl) && decEl.ValueKind == JsonValueKind.Number)
        {
            session.Dec = decEl.GetDouble();
        }

        if (root.TryGetProperty("shotsTaken", out var takenEl) && takenEl.ValueKind == JsonValueKind.Number)
        {
            session.ShotsTaken = takenEl.GetInt32();
        }

        if (root.TryGetProperty("shotsStacked", out var stackedEl) && stackedEl.ValueKind == JsonValueKind.Number)
        {
            session.ShotsStacked = stackedEl.GetInt32();
        }

        if (root.TryGetProperty("shotsToTake", out var toTakeEl) && toTakeEl.ValueKind == JsonValueKind.Number)
        {
            session.ShotsToTake = toTakeEl.GetInt32();
        }
    }

    private static string? ResolveThumbnail(string dir)
    {
        var stackedThumbnail = Path.Combine(dir, "stacked_thumbnail.jpg");
        if (File.Exists(stackedThumbnail))
        {
            return stackedThumbnail;
        }

        var thumbnailDir = Path.Combine(dir, "Thumbnail");
        if (!Directory.Exists(thumbnailDir))
        {
            return null;
        }

        return Directory.EnumerateFiles(thumbnailDir, "*.jpg").FirstOrDefault();
    }
}

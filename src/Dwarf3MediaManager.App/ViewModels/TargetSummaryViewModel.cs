using System.Windows.Media.Imaging;
using Dwarf3MediaManager.App.Helpers;
using Dwarf3MediaManager.Core.Models;
using Dwarf3MediaManager.Core.Sky;

namespace Dwarf3MediaManager.App.ViewModels;

/// <summary>Aggregates every catalog session captured of the same target into one summary card.</summary>
public class TargetSummaryViewModel
{
    public string TargetName { get; }
    public string? CommonName { get; }
    public bool HasCommonName => CommonName is not null;
    public int SessionCount { get; }
    public int BestRating { get; }
    public bool HasBestRating => BestRating > 0;
    public BitmapImage? Thumbnail { get; }
    public double TotalIntegrationSeconds { get; }

    public TargetSummaryViewModel(string targetName, IReadOnlyList<Session> sessions)
    {
        TargetName = targetName;
        CommonName = CommonNameCatalog.TryGetCommonName(targetName);
        SessionCount = sessions.Count;
        BestRating = sessions.Count == 0 ? 0 : sessions.Max(s => s.Rating);
        TotalIntegrationSeconds = sessions.Sum(s => (s.ExposureSeconds ?? 0) * (s.ShotsStacked ?? 0));

        var representative = sessions
            .Select(s => (Session: s, Hero: s.GetExistingHeroImagePath()))
            .Where(s => (s.Hero ?? s.Session.ThumbnailPath) is not null)
            .OrderByDescending(s => s.Hero is not null)
            .ThenByDescending(s => s.Session.Rating)
            .ThenByDescending(s => s.Session.CaptureTimestamp)
            .FirstOrDefault();
        Thumbnail = ThumbnailLoader.Load(representative.Hero ?? representative.Session?.ThumbnailPath, decodePixelWidth: 320);
    }

    public string TotalIntegrationDisplay
    {
        get
        {
            var span = TimeSpan.FromSeconds(TotalIntegrationSeconds);
            if (span.TotalHours >= 1)
            {
                return $"{(int)span.TotalHours}h {span.Minutes}m total";
            }

            if (span.TotalMinutes >= 1)
            {
                return $"{(int)span.TotalMinutes}m {span.Seconds}s total";
            }

            return $"{(int)span.TotalSeconds}s total";
        }
    }

    public string SessionCountDisplay => SessionCount == 1 ? "1 session" : $"{SessionCount} sessions";
}

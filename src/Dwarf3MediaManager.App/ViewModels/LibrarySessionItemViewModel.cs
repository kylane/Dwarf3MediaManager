using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Dwarf3MediaManager.App.Helpers;
using Dwarf3MediaManager.Core.Models;
using Dwarf3MediaManager.Core.Sky;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class LibrarySessionItemViewModel : ObservableObject
{
    public Session Session { get; }
    public BitmapImage? Thumbnail { get; }
    public ObservableCollection<string> Tags { get; }

    /// <summary>True when a folder matching this session's dedup key is still present on a connected Dwarf3.</summary>
    public bool IsStillOnDevice { get; }

    [ObservableProperty]
    private int _rating;

    /// <summary>Raised whenever the user changes the rating, so the owner can persist it.</summary>
    public event Action<LibrarySessionItemViewModel>? RatingChanged;

    /// <summary>Raised whenever the user adds/removes a tag, so the owner can persist it.</summary>
    public event Action<LibrarySessionItemViewModel>? TagsChanged;

    public LibrarySessionItemViewModel(Session session, bool isStillOnDevice)
    {
        Session = session;
        IsStillOnDevice = isStillOnDevice;
        Thumbnail = ThumbnailLoader.Load(session.ThumbnailPath, decodePixelWidth: 320);
        _rating = session.Rating;
        Tags = new ObservableCollection<string>(SplitTags(session.TagsRaw));
    }

    partial void OnRatingChanged(int value)
    {
        Session.Rating = value;
        RatingChanged?.Invoke(this);
    }

    public void AddTag(string tag)
    {
        tag = tag.Trim();
        if (tag.Length == 0 || Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        Tags.Add(tag);
        PersistTags();
    }

    public void RemoveTag(string tag)
    {
        if (Tags.Remove(tag))
        {
            PersistTags();
        }
    }

    private void PersistTags()
    {
        Session.TagsRaw = Tags.Count == 0 ? null : string.Join(';', Tags);
        TagsChanged?.Invoke(this);
    }

    private static IEnumerable<string> SplitTags(string? tagsRaw) =>
        string.IsNullOrWhiteSpace(tagsRaw)
            ? []
            : tagsRaw.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Resolves the full-resolution stacked image for the lightbox, falling back to the thumbnail.</summary>
    public string? ResolveFullImagePath()
    {
        var fullPath = Path.Combine(Session.ImportedPath, "stacked.jpg");
        return File.Exists(fullPath) ? fullPath : Session.ThumbnailPath;
    }

    public string TargetName => Session.TargetName ?? "(unknown target)";
    public string? CommonName => CommonNameCatalog.TryGetCommonName(Session.TargetName);
    public bool HasCommonName => CommonName is not null;
    public string Camera => Session.Camera.ToString();
    public string CapturedDisplay => Session.CaptureTimestamp?.ToString("g") ?? "—";
    public string ExposureDisplay => Session.ExposureRaw is null ? "—" : $"{Session.ExposureRaw}s";
    public string GainDisplay => Session.Gain?.ToString() ?? "—";
    public string LensDisplay => Session.IrMode ?? "—";
    public string ShotsDisplay => $"{Session.ShotsStacked?.ToString() ?? "?"} / {Session.ShotsTaken?.ToString() ?? "?"}";
    public string SizeDisplay => SizeFormatter.Format(Session.SizeBytes);

    public string StatusDisplay => Session.ImportStatus switch
    {
        ImportStatus.Complete => "Complete",
        ImportStatus.PartiallyCopied => "Incomplete capture",
        ImportStatus.NoData => "Empty",
        _ => Session.ImportStatus.ToString(),
    };
}

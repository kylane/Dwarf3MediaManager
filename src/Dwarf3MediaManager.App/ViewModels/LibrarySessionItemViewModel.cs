using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Dwarf3MediaManager.App.Helpers;
using Dwarf3MediaManager.Core.Models;
using Dwarf3MediaManager.Core.Processing;
using Dwarf3MediaManager.Core.Sky;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class LibrarySessionItemViewModel : ObservableObject
{
    public Session Session { get; }

    [ObservableProperty]
    private BitmapImage? _thumbnail;

    /// <summary>The telescope's 16-bit FITS stack, if the session has one.</summary>
    public string? StackPath { get; }
    public bool HasStack => StackPath is not null;

    /// <summary>True for moon sessions that have a stack the script can work from.</summary>
    public bool CanMakeMineralMoon { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMineralMoonIdle))]
    private bool _isMineralMoonRunning;

    public bool IsMineralMoonIdle => !IsMineralMoonRunning;

    public bool HasHeroImage => Session.GetExistingHeroImagePath() is not null;

    public string ShareImagePath => MineralMoonRunner.GetShareImagePath(Session.ImportedPath);
    public bool HasShareImage => File.Exists(ShareImagePath);

    /// <summary>Hidden once both images exist; removing the hero image (or losing a file) brings it back.</summary>
    public bool ShowMineralMoonButton => CanMakeMineralMoon && !(HasHeroImage && HasShareImage);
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
        _thumbnail = LoadThumbnail();
        StackPath = MineralMoonRunner.FindStack(session.ImportedPath);
        CanMakeMineralMoon = HasStack && MineralMoonRunner.IsMoonTarget(session.TargetName);
        _rating = session.Rating;
        Tags = new ObservableCollection<string>(SplitTags(session.TagsRaw));
    }

    partial void OnRatingChanged(int value)
    {
        Session.Rating = value;
        RatingChanged?.Invoke(this);
    }

    public void SetHeroImage(string? path)
    {
        Session.HeroImagePath = path;
        Thumbnail = LoadThumbnail();
        OnPropertyChanged(nameof(HasHeroImage));
        OnPropertyChanged(nameof(HasShareImage));
        OnPropertyChanged(nameof(ShowMineralMoonButton));
    }

    private BitmapImage? LoadThumbnail() =>
        ThumbnailLoader.Load(Session.GetExistingHeroImagePath() ?? Session.ThumbnailPath, decodePixelWidth: 320);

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

    /// <summary>Resolves the lightbox image: the hero if there is one, else the full-resolution stack, else the thumbnail.</summary>
    public string? ResolveFullImagePath()
    {
        if (Session.GetExistingHeroImagePath() is { } hero)
        {
            return hero;
        }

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

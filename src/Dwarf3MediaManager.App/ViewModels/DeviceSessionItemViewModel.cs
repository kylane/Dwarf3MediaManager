using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Dwarf3MediaManager.App.Helpers;
using Dwarf3MediaManager.Core.Import;
using Dwarf3MediaManager.Core.Models;
using Dwarf3MediaManager.Core.Sky;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class DeviceSessionItemViewModel : ObservableObject
{
    public ScannedSession Scanned { get; }
    public BitmapImage? Thumbnail { get; }

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isImporting;

    [ObservableProperty]
    private double _importProgress;

    [ObservableProperty]
    private string? _errorMessage;

    public DeviceSessionItemViewModel(ScannedSession scanned)
    {
        Scanned = scanned;
        Thumbnail = ThumbnailLoader.Load(scanned.ThumbnailPath, decodePixelWidth: 320);
    }

    public string TargetName => Scanned.TargetName ?? "(unknown target)";
    public string? CommonName => CommonNameCatalog.TryGetCommonName(Scanned.TargetName);
    public bool HasCommonName => CommonName is not null;
    public string Camera => Scanned.Camera.ToString();
    public string CapturedDisplay => Scanned.CaptureTimestamp?.ToString("g") ?? "—";
    public string ExposureDisplay => Scanned.ExposureRaw is null ? "—" : $"{Scanned.ExposureRaw}s";
    public string GainDisplay => Scanned.Gain?.ToString() ?? "—";
    public string ShotsDisplay => $"{Scanned.ShotsStacked?.ToString() ?? "?"} / {Scanned.ShotsTaken?.ToString() ?? "?"}";
    public string SizeDisplay => SizeFormatter.Format(Scanned.SizeBytes);

    public string StatusDisplay => Scanned.ImportStatus switch
    {
        ImportStatus.Complete => "Complete",
        ImportStatus.PartiallyCopied => "Incomplete capture",
        ImportStatus.NoData => "Empty",
        _ => Scanned.ImportStatus.ToString(),
    };
}

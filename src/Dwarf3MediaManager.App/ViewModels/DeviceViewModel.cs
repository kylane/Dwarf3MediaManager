using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dwarf3MediaManager.Core.Catalog;
using Dwarf3MediaManager.Core.Import;
using Dwarf3MediaManager.Core.Settings;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class DeviceViewModel(
    CatalogRepository repository,
    SessionImporter importer,
    Func<AppSettings> getSettings) : ObservableObject
{
    private readonly List<DeviceSessionItemViewModel> _sessions = [];

    /// <summary>The filtered + sorted view of _sessions that the UI actually binds to.</summary>
    public ObservableCollection<DeviceSessionItemViewModel> DisplayedSessions { get; } = [];

    public SortOptionItem[] SortOptions => SortOptionItem.WithoutRating;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _searchText;

    [ObservableProperty]
    private SortOptionItem _selectedSort = SortOptionItem.WithoutRating[0];

    /// <summary>Raised after one or more sessions finish importing, so the Library tab can reload.</summary>
    public event Func<Task>? SessionsImported;

    partial void OnSearchTextChanged(string? value) => ApplyFilterAndSort();

    partial void OnSelectedSortChanged(SortOptionItem value) => ApplyFilterAndSort();

    [RelayCommand]
    public async Task RefreshAsync()
    {
        IsBusy = true;
        StatusMessage = "Scanning...";
        _sessions.Clear();
        DisplayedSessions.Clear();
        try
        {
            var settings = getSettings();
            var root = string.IsNullOrWhiteSpace(settings.DevicePath)
                ? Dwarf3SessionScanner.DetectDeviceRoots().FirstOrDefault()
                : settings.DevicePath;

            if (root is null)
            {
                StatusMessage = "No Dwarf3 device detected. Connect it, or set a device path in Settings.";
                return;
            }

            var scanned = await Dwarf3SessionScanner.ScanAsync(root);
            var existingKeys = await repository.GetAllDedupKeysAsync();
            var pending = scanned.Where(s => !existingKeys.Contains(s.DedupKey)).ToList();

            foreach (var session in pending)
            {
                _sessions.Add(new DeviceSessionItemViewModel(session));
            }

            ApplyFilterAndSort();

            StatusMessage = pending.Count == 0
                ? $"Everything on the device is already imported ({scanned.Count} session(s) found at {root})."
                : $"{pending.Count} of {scanned.Count} session(s) at {root} are ready to import.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Couldn't scan the device: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task ImportSelectedAsync() => ImportAsync(_sessions.Where(s => s.IsSelected).ToList());

    [RelayCommand]
    private Task ImportAllAsync() => ImportAsync([.. _sessions]);

    private async Task ImportAsync(List<DeviceSessionItemViewModel> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var albumPath = getSettings().AlbumPath;
            foreach (var item in items)
            {
                item.IsImporting = true;
                item.ErrorMessage = null;
                var progress = new Progress<double>(p => item.ImportProgress = p);
                try
                {
                    await importer.ImportAsync(item.Scanned, albumPath, progress);
                    _sessions.Remove(item);
                }
                catch (Exception ex)
                {
                    item.ErrorMessage = ex.Message;
                }
                finally
                {
                    item.IsImporting = false;
                }
            }

            ApplyFilterAndSort();

            if (SessionsImported is not null)
            {
                await SessionsImported.Invoke();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyFilterAndSort()
    {
        IEnumerable<DeviceSessionItemViewModel> query = _sessions;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var term = SearchText.Trim();
            query = query.Where(s =>
                s.TargetName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.Camera.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.StatusDisplay.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        query = SelectedSort.Value switch
        {
            SortOption.DateNewest => query.OrderByDescending(s => s.Scanned.CaptureTimestamp),
            SortOption.DateOldest => query.OrderBy(s => s.Scanned.CaptureTimestamp),
            SortOption.TargetAToZ => query.OrderBy(s => s.TargetName, StringComparer.OrdinalIgnoreCase),
            _ => query,
        };

        DisplayedSessions.Clear();
        foreach (var item in query)
        {
            DisplayedSessions.Add(item);
        }
    }
}

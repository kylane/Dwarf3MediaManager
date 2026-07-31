using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dwarf3MediaManager.App.Views;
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

    // Nothing else may run a scan or import while one is already in flight — without this,
    // clicking a second import button mid-batch can process the same session twice
    // concurrently (one insert succeeds, the other then crashes hitting the same row).
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportSelectedAndRemoveCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToggleSelectAllCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _searchText;

    [ObservableProperty]
    private SortOptionItem _selectedSort = SortOptionItem.WithoutRating[0];

    /// <summary>True when every currently displayed session is checked — drives the Select/Deselect All button.</summary>
    [ObservableProperty]
    private bool _allSelected;

    /// <summary>Raised after one or more sessions finish importing, so the Library tab can reload.</summary>
    public event Func<Task>? SessionsImported;

    partial void OnSearchTextChanged(string? value) => ApplyFilterAndSort();

    partial void OnSelectedSortChanged(SortOptionItem value) => ApplyFilterAndSort();

    private bool CanRunWhenIdle() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanRunWhenIdle))]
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

            // Show everything actually on the device, imported or not — the "In Library" pill
            // on each card carries that status instead of the list silently hiding entries.
            var scanned = await Dwarf3SessionScanner.ScanAsync(root);
            var existingKeys = await repository.GetAllDedupKeysAsync();

            foreach (var session in scanned)
            {
                var item = new DeviceSessionItemViewModel(session, existingKeys.Contains(session.DedupKey));
                item.SelectionChanged += OnItemSelectionChanged;
                _sessions.Add(item);
            }

            ApplyFilterAndSort();

            var pendingCount = scanned.Count(s => !existingKeys.Contains(s.DedupKey));
            StatusMessage = pendingCount == 0
                ? $"Everything on the device is already imported ({scanned.Count} session(s) found at {root})."
                : $"{pendingCount} of {scanned.Count} session(s) at {root} are ready to import.";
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

    [RelayCommand(CanExecute = nameof(CanRunWhenIdle))]
    private Task ImportSelectedAsync() => ImportAsync(_sessions.Where(s => s.IsSelected).ToList(), deleteSourceAfterImport: false);

    [RelayCommand(CanExecute = nameof(CanRunWhenIdle))]
    private Task ImportSelectedAndRemoveAsync() => ImportAsync(_sessions.Where(s => s.IsSelected).ToList(), deleteSourceAfterImport: true);

    [RelayCommand(CanExecute = nameof(CanRunWhenIdle))]
    private void ToggleSelectAll()
    {
        var newValue = !AllSelected;
        foreach (var item in DisplayedSessions)
        {
            item.IsSelected = newValue;
        }
    }

    private void OnItemSelectionChanged(DeviceSessionItemViewModel item) => UpdateAllSelected();

    private void UpdateAllSelected() =>
        AllSelected = DisplayedSessions.Count > 0 && DisplayedSessions.All(s => s.IsSelected);

    private async Task ImportAsync(List<DeviceSessionItemViewModel> items, bool deleteSourceAfterImport)
    {
        if (items.Count == 0)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var albumPath = getSettings().AlbumPath;

            // Once the user picks "apply to all remaining conflicts", stop asking again for
            // the rest of this batch and just reuse that choice.
            bool? applyToAllOverwrite = null;

            foreach (var item in items)
            {
                item.ErrorMessage = null;

                var overwrite = false;
                if (Directory.Exists(SessionImporter.GetDestinationPath(item.Scanned, albumPath)))
                {
                    if (applyToAllOverwrite is not null)
                    {
                        overwrite = applyToAllOverwrite.Value;
                    }
                    else
                    {
                        var dialog = new FolderConflictDialog(item.Scanned.DedupKey) { Owner = Application.Current.MainWindow };
                        dialog.ShowDialog();
                        overwrite = dialog.Choice == FolderConflictChoice.Overwrite;
                        if (dialog.ApplyToAll)
                        {
                            applyToAllOverwrite = overwrite;
                        }
                    }

                    if (!overwrite)
                    {
                        continue;
                    }
                }

                item.IsImporting = true;
                var progress = new Progress<double>(p => item.ImportProgress = p);
                try
                {
                    await importer.ImportAsync(item.Scanned, albumPath, progress, deleteSourceAfterImport, overwrite);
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

        UpdateAllSelected();
    }
}

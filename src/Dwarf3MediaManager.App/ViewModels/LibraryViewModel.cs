using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dwarf3MediaManager.Core.Catalog;
using Dwarf3MediaManager.Core.Import;
using Dwarf3MediaManager.Core.Processing;
using Dwarf3MediaManager.Core.Settings;
using Dwarf3MediaManager.Core.Tools;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class LibraryViewModel(CatalogRepository repository, Func<AppSettings> getSettings) : ObservableObject
{
    /// <summary>
    /// Session folders with a mineral moon run in flight. Static so that neither a Refresh nor a
    /// settings change (which rebuilds this view model) lets a second run start on the same folder.
    /// </summary>
    private static readonly HashSet<string> MineralMoonsRunning = new(StringComparer.OrdinalIgnoreCase);

    private readonly List<LibrarySessionItemViewModel> _sessions = [];
    private DispatcherTimer? _errorAutoDismissTimer;

    /// <summary>The filtered + sorted view of _sessions that the UI actually binds to.</summary>
    public ObservableCollection<LibrarySessionItemViewModel> DisplayedSessions { get; } = [];

    /// <summary>Per-target aggregate cards, populated only when SelectedSort is Targets.</summary>
    public ObservableCollection<TargetSummaryViewModel> DisplayedTargets { get; } = [];

    public SortOptionItem[] SortOptions => SortOptionItem.WithRating;

    [ObservableProperty]
    private bool _isLoading;

    /// <summary>What LoadAsync is doing right now — shown on the splash screen.</summary>
    [ObservableProperty]
    private string? _loadStatus;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _searchText;

    [ObservableProperty]
    private SortOptionItem _selectedSort = SortOptionItem.WithRating[0];

    [ObservableProperty]
    private bool _isTargetView;

    [ObservableProperty]
    private string _countLabel = "0 session(s)";

    partial void OnSearchTextChanged(string? value) => ApplyFilterAndSort();

    partial void OnSelectedSortChanged(SortOptionItem value) => ApplyFilterAndSort();

    partial void OnIsTargetViewChanged(bool value) => OnPropertyChanged(nameof(ShowSessionCards));

    partial void OnErrorMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasErrorMessage));

        _errorAutoDismissTimer ??= CreateErrorAutoDismissTimer();
        _errorAutoDismissTimer.Stop();
        if (!string.IsNullOrEmpty(value))
        {
            _errorAutoDismissTimer.Start();
        }
    }

    /// <summary>Inverse of IsTargetView, for the session-card grid's Visibility binding.</summary>
    public bool ShowSessionCards => !IsTargetView;

    /// <summary>Whether the dismissable advisory banner should be visible.</summary>
    public bool HasErrorMessage => !string.IsNullOrEmpty(ErrorMessage);

    [RelayCommand]
    private void DismissError() => ErrorMessage = null;

    private DispatcherTimer CreateErrorAutoDismissTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        timer.Tick += (_, _) => ErrorMessage = null;
        return timer;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var settings = getSettings();

            // Catch up on anything already sitting in the album folder but not yet in the catalog
            // (e.g. sessions copied there before this app existed).
            // Each step runs off the UI thread: SQLite and the file system are effectively synchronous.
            LoadStatus = "Checking the album for new sessions…";
            await Task.Run(() => AlbumReconciler.ReconcileAsync(settings.AlbumPath, repository));

            LoadStatus = "Reading the catalog…";
            var sessions = await Task.Run(() => repository.GetAllSessionsAsync());

            // Prune catalog rows whose folder is no longer on disk (renamed, deleted, or replaced
            // by a later re-capture with a new timestamped folder name) — nothing else ever
            // removes these, so a stale row would otherwise render as a tile forever.
            var missing = await Task.Run(() => sessions.Where(s => !Directory.Exists(s.ImportedPath)).ToList());
            if (missing.Count > 0)
            {
                await repository.DeleteSessionsAsync(missing.Select(s => s.Id));
                var missingIds = missing.Select(s => s.Id).ToHashSet();
                sessions = sessions.Where(s => !missingIds.Contains(s.Id)).ToList();
                ErrorMessage = missing.Count == 1
                    ? "Removed 1 session whose folder could no longer be found on disk."
                    : $"Removed {missing.Count} sessions whose folders could no longer be found on disk.";
            }

            // If a Dwarf3 is currently connected, flag sessions whose original capture is still
            // sitting on it — a folder-name-only scan, not the full per-session parse.
            LoadStatus = "Looking for the telescope…";
            var onDeviceKeys = await Task.Run(() =>
            {
                var deviceRoot = string.IsNullOrWhiteSpace(settings.DevicePath)
                    ? Dwarf3SessionScanner.DetectDeviceRoots().FirstOrDefault()
                    : settings.DevicePath;
                return deviceRoot is not null
                    ? Dwarf3SessionScanner.GetDedupKeysOnDevice(deviceRoot).ToHashSet()
                    : new HashSet<string>();
            });

            // Item view models decode their thumbnails (frozen bitmaps), so build them off the UI thread too.
            var thumbnailProgress = new Progress<int>(done => LoadStatus = $"Loading thumbnails… {done} of {sessions.Count}");
            var items = await Task.Run(() => sessions.Select((session, index) =>
            {
                if (index % 5 == 0)
                {
                    ((IProgress<int>)thumbnailProgress).Report(index);
                }

                return new LibrarySessionItemViewModel(session, onDeviceKeys.Contains(session.DedupKey));
            }).ToList());

            LoadStatus = "Building the library view…";

            foreach (var item in _sessions)
            {
                item.RatingChanged -= OnItemRatingChanged;
                item.TagsChanged -= OnItemTagsChanged;
            }

            _sessions.Clear();
            foreach (var item in items)
            {
                item.IsMineralMoonRunning = MineralMoonsRunning.Contains(item.Session.ImportedPath);
                item.RatingChanged += OnItemRatingChanged;
                item.TagsChanged += OnItemTagsChanged;
                _sessions.Add(item);
            }

            ApplyFilterAndSort();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Couldn't load the library: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task CreateMineralMoonAsync(LibrarySessionItemViewModel item)
    {
        var folder = item.Session.ImportedPath;
        if (!MineralMoonsRunning.Add(folder))
        {
            return;
        }

        item.IsMineralMoonRunning = true;
        ErrorMessage = null;
        try
        {
            var script = Path.Combine(AppContext.BaseDirectory, "mineral-moon", "mineral_moon.py");
            var result = await MineralMoonRunner.RunAsync(folder, script);
            await repository.SetHeroImageAsync(item.Session.Id, result.HeroImagePath);
            ShowHeroImage(folder, result.HeroImagePath);

            if (result.Warnings.Count > 0)
            {
                ErrorMessage = $"Mineral moon made, with a warning: {string.Join(" ", result.Warnings)}";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Mineral moon failed for {item.TargetName} ({item.CapturedDisplay}): {ex.Message}";
        }
        finally
        {
            MineralMoonsRunning.Remove(folder);
            foreach (var current in ItemsFor(folder))
            {
                current.IsMineralMoonRunning = false;
            }
        }
    }

    /// <summary>Goes back to the original thumbnail. The generated files stay in the session folder.</summary>
    public async Task RemoveHeroImageAsync(LibrarySessionItemViewModel item)
    {
        try
        {
            await repository.SetHeroImageAsync(item.Session.Id, null);
            ShowHeroImage(item.Session.ImportedPath, null);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Couldn't remove the hero image: {ex.Message}";
        }
    }

    public void OpenInAstroWizard(LibrarySessionItemViewModel item)
    {
        if (item.StackPath is not null)
        {
            Launch("AstroWizard", getSettings().AstroWizardPath, ExternalTools.AstroWizardExe, item.StackPath);
        }
    }

    public void OpenInStackingWizard(LibrarySessionItemViewModel item) =>
        Launch("StackingWizard", getSettings().StackingWizardPath, ExternalTools.StackingWizardExe, argument: null,
            beforeStart: () => ExternalTools.SetStackingWizardFolder(
                ExternalTools.StackingWizardSettingsPath, item.Session.ImportedPath));

    private void Launch(string name, string? configuredPath, string exeName, string? argument, Action? beforeStart = null)
    {
        var exe = ExternalTools.ResolvePath(configuredPath, getSettings().AlbumPath, exeName);
        if (!File.Exists(exe))
        {
            ErrorMessage = $"{name} wasn't found at {exe}. Set its location in Settings.";
            return;
        }

        try
        {
            try
            {
                beforeStart?.Invoke();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ErrorMessage = $"{name} will open, but its starting folder couldn't be set: {ex.Message}";
            }

            var startInfo = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)! };
            if (argument is not null)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Couldn't start {name}: {ex.Message}";
        }
    }

    // Looked up by folder because a Refresh during a run replaces the item view models.
    private IEnumerable<LibrarySessionItemViewModel> ItemsFor(string folder) =>
        _sessions.Where(s => string.Equals(s.Session.ImportedPath, folder, StringComparison.OrdinalIgnoreCase));

    private void ShowHeroImage(string folder, string? heroImagePath)
    {
        foreach (var item in ItemsFor(folder))
        {
            item.SetHeroImage(heroImagePath);
        }

        // Session cards update themselves; target cards are built once, so rebuild them.
        if (IsTargetView)
        {
            ApplyFilterAndSort();
        }
    }

    private async void OnItemRatingChanged(LibrarySessionItemViewModel item)
    {
        await repository.SetRatingAsync(item.Session.Id, item.Rating);
        if (SelectedSort.Value == SortOption.RatingHighToLow)
        {
            ApplyFilterAndSort();
        }
    }

    private async void OnItemTagsChanged(LibrarySessionItemViewModel item)
    {
        await repository.SetTagsAsync(item.Session.Id, item.Session.TagsRaw);
    }

    private void ApplyFilterAndSort()
    {
        IEnumerable<LibrarySessionItemViewModel> query = _sessions;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var term = SearchText.Trim();
            query = query.Where(s =>
                s.TargetName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.Camera.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.StatusDisplay.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.Tags.Any(t => t.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        if (SelectedSort.Value == SortOption.Targets)
        {
            IsTargetView = true;

            var summaries = query
                .GroupBy(s => s.TargetName)
                .Select(g => new TargetSummaryViewModel(g.Key, g.Select(s => s.Session).ToList()))
                .OrderByDescending(t => t.TotalIntegrationSeconds)
                .ToList();

            DisplayedTargets.Clear();
            foreach (var summary in summaries)
            {
                DisplayedTargets.Add(summary);
            }

            CountLabel = summaries.Count == 1 ? "1 target" : $"{summaries.Count} targets";
            return;
        }

        IsTargetView = false;

        query = SelectedSort.Value switch
        {
            SortOption.DateNewest => query.OrderByDescending(s => s.Session.CaptureTimestamp),
            SortOption.DateOldest => query.OrderBy(s => s.Session.CaptureTimestamp),
            SortOption.RatingHighToLow => query.OrderByDescending(s => s.Rating).ThenByDescending(s => s.Session.CaptureTimestamp),
            SortOption.TargetAToZ => query.OrderBy(s => s.TargetName, StringComparer.OrdinalIgnoreCase),
            _ => query,
        };

        var sessions = query.ToList();
        DisplayedSessions.Clear();
        foreach (var item in sessions)
        {
            DisplayedSessions.Add(item);
        }

        CountLabel = sessions.Count == 1 ? "1 session" : $"{sessions.Count} session(s)";
    }
}

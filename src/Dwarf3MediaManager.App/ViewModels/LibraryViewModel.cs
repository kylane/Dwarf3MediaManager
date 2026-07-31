using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dwarf3MediaManager.Core.Catalog;
using Dwarf3MediaManager.Core.Import;
using Dwarf3MediaManager.Core.Settings;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class LibraryViewModel(CatalogRepository repository, Func<AppSettings> getSettings) : ObservableObject
{
    private readonly List<LibrarySessionItemViewModel> _sessions = [];
    private DispatcherTimer? _errorAutoDismissTimer;

    /// <summary>The filtered + sorted view of _sessions that the UI actually binds to.</summary>
    public ObservableCollection<LibrarySessionItemViewModel> DisplayedSessions { get; } = [];

    /// <summary>Per-target aggregate cards, populated only when SelectedSort is Targets.</summary>
    public ObservableCollection<TargetSummaryViewModel> DisplayedTargets { get; } = [];

    public SortOptionItem[] SortOptions => SortOptionItem.WithRating;

    [ObservableProperty]
    private bool _isLoading;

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
            await AlbumReconciler.ReconcileAsync(settings.AlbumPath, repository);

            var sessions = await repository.GetAllSessionsAsync();

            // Prune catalog rows whose folder is no longer on disk (renamed, deleted, or replaced
            // by a later re-capture with a new timestamped folder name) — nothing else ever
            // removes these, so a stale row would otherwise render as a tile forever.
            var missing = sessions.Where(s => !Directory.Exists(s.ImportedPath)).ToList();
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
            var deviceRoot = string.IsNullOrWhiteSpace(settings.DevicePath)
                ? Dwarf3SessionScanner.DetectDeviceRoots().FirstOrDefault()
                : settings.DevicePath;
            var onDeviceKeys = deviceRoot is not null
                ? Dwarf3SessionScanner.GetDedupKeysOnDevice(deviceRoot).ToHashSet()
                : new HashSet<string>();

            foreach (var item in _sessions)
            {
                item.RatingChanged -= OnItemRatingChanged;
                item.TagsChanged -= OnItemTagsChanged;
            }

            _sessions.Clear();
            foreach (var session in sessions)
            {
                var item = new LibrarySessionItemViewModel(session, onDeviceKeys.Contains(session.DedupKey));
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

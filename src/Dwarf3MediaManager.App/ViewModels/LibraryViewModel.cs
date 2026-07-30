using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dwarf3MediaManager.Core.Catalog;
using Dwarf3MediaManager.Core.Import;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class LibraryViewModel(CatalogRepository repository, Func<string> getAlbumPath) : ObservableObject
{
    private readonly List<LibrarySessionItemViewModel> _sessions = [];

    /// <summary>The filtered + sorted view of _sessions that the UI actually binds to.</summary>
    public ObservableCollection<LibrarySessionItemViewModel> DisplayedSessions { get; } = [];

    public SortOptionItem[] SortOptions => SortOptionItem.WithRating;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _searchText;

    [ObservableProperty]
    private SortOptionItem _selectedSort = SortOptionItem.WithRating[0];

    partial void OnSearchTextChanged(string? value) => ApplyFilterAndSort();

    partial void OnSelectedSortChanged(SortOptionItem value) => ApplyFilterAndSort();

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            // Catch up on anything already sitting in the album folder but not yet in the catalog
            // (e.g. sessions copied there before this app existed).
            await AlbumReconciler.ReconcileAsync(getAlbumPath(), repository);

            var sessions = await repository.GetAllSessionsAsync();

            foreach (var item in _sessions)
            {
                item.RatingChanged -= OnItemRatingChanged;
                item.TagsChanged -= OnItemTagsChanged;
            }

            _sessions.Clear();
            foreach (var session in sessions)
            {
                var item = new LibrarySessionItemViewModel(session);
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

        query = SelectedSort.Value switch
        {
            SortOption.DateNewest => query.OrderByDescending(s => s.Session.CaptureTimestamp),
            SortOption.DateOldest => query.OrderBy(s => s.Session.CaptureTimestamp),
            SortOption.RatingHighToLow => query.OrderByDescending(s => s.Rating).ThenByDescending(s => s.Session.CaptureTimestamp),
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

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dwarf3MediaManager.Core.Catalog;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class TargetsViewModel(CatalogRepository repository) : ObservableObject
{
    public ObservableCollection<TargetSummaryViewModel> Targets { get; } = [];

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string? _errorMessage;

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var sessions = await repository.GetAllSessionsAsync();
            var summaries = sessions
                .GroupBy(s => string.IsNullOrWhiteSpace(s.TargetName) ? "(unknown target)" : s.TargetName!)
                .Select(g => new TargetSummaryViewModel(g.Key, g.ToList()))
                .OrderByDescending(t => t.TotalIntegrationSeconds);

            Targets.Clear();
            foreach (var summary in summaries)
            {
                Targets.Add(summary);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Couldn't load targets: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }
}

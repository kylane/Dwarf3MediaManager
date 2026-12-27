using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dwarf3MediaManager.Core.Settings;
using Microsoft.Win32;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    [ObservableProperty]
    private string _albumPath;

    [ObservableProperty]
    private string? _devicePath;

    [ObservableProperty]
    private string? _astroWizardPath;

    [ObservableProperty]
    private string? _stackingWizardPath;

    public SettingsViewModel(AppSettings settings)
    {
        _albumPath = settings.AlbumPath;
        _devicePath = settings.DevicePath;
        _astroWizardPath = settings.AstroWizardPath;
        _stackingWizardPath = settings.StackingWizardPath;
    }

    public AppSettings ToAppSettings() => new()
    {
        AlbumPath = AlbumPath,
        DevicePath = string.IsNullOrWhiteSpace(DevicePath) ? null : DevicePath,
        AstroWizardPath = string.IsNullOrWhiteSpace(AstroWizardPath) ? null : AstroWizardPath,
        StackingWizardPath = string.IsNullOrWhiteSpace(StackingWizardPath) ? null : StackingWizardPath,
    };

    [RelayCommand]
    private void BrowseAstroWizardPath() =>
        AstroWizardPath = BrowseForProgram("Choose AstroWizard", AstroWizardPath) ?? AstroWizardPath;

    [RelayCommand]
    private void BrowseStackingWizardPath() =>
        StackingWizardPath = BrowseForProgram("Choose StackingWizard", StackingWizardPath) ?? StackingWizardPath;

    private string? BrowseForProgram(string title, string? current)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = "Programs (*.exe)|*.exe" };
        var folder = string.IsNullOrWhiteSpace(current) ? AlbumPath : Path.GetDirectoryName(current);
        if (Directory.Exists(folder))
        {
            dialog.InitialDirectory = folder;
        }

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    [RelayCommand]
    private void BrowseAlbumPath()
    {
        var dialog = new OpenFolderDialog { Title = "Choose album folder" };
        if (Directory.Exists(AlbumPath))
        {
            dialog.InitialDirectory = AlbumPath;
        }

        if (dialog.ShowDialog() == true)
        {
            AlbumPath = dialog.FolderName;
        }
    }

    [RelayCommand]
    private void BrowseDevicePath()
    {
        var dialog = new OpenFolderDialog { Title = "Choose device folder" };
        if (!string.IsNullOrWhiteSpace(DevicePath) && Directory.Exists(DevicePath))
        {
            dialog.InitialDirectory = DevicePath;
        }

        if (dialog.ShowDialog() == true)
        {
            DevicePath = dialog.FolderName;
        }
    }
}

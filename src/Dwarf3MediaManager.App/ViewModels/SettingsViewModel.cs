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

    public SettingsViewModel(AppSettings settings)
    {
        _albumPath = settings.AlbumPath;
        _devicePath = settings.DevicePath;
    }

    public AppSettings ToAppSettings() => new()
    {
        AlbumPath = AlbumPath,
        DevicePath = string.IsNullOrWhiteSpace(DevicePath) ? null : DevicePath,
    };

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

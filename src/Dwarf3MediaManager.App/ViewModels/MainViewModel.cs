using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dwarf3MediaManager.App.Helpers;
using Dwarf3MediaManager.App.Views;
using Dwarf3MediaManager.Core.Catalog;
using Dwarf3MediaManager.Core.Import;
using Dwarf3MediaManager.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace Dwarf3MediaManager.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly SettingsService _settingsService;

    [ObservableProperty]
    private AppSettings _settings;

    [ObservableProperty]
    private LibraryViewModel _library;

    [ObservableProperty]
    private DeviceViewModel _device;

    [ObservableProperty]
    private BitmapImage? _backgroundImage;

    [ObservableProperty]
    private bool _isPreviewOpen;

    [ObservableProperty]
    private BitmapImage? _previewImage;

    [ObservableProperty]
    private string? _previewTitle;

    public MainViewModel(SettingsService settingsService)
    {
        _settingsService = settingsService;
        Settings = settingsService.Load();
        BackgroundImage = BackgroundImagePicker.PickRandom(Settings.AlbumPath);

        var (repository, importer) = BuildServices(Settings);
        Library = new LibraryViewModel(repository, () => Settings);
        Device = new DeviceViewModel(repository, importer, () => Settings);
        WireEvents();
    }

    private void WireEvents()
    {
        Device.SessionsImported += async () => await Library.LoadCommand.ExecuteAsync(null);
    }

    /// <summary>Reloads both tabs after a settings change; startup does its own loading in App.</summary>
    private async Task InitializeAsync()
    {
        await Library.LoadCommand.ExecuteAsync(null);
        await Device.RefreshCommand.ExecuteAsync(null);
    }

    /// <summary>Opens the in-window preview overlay for the given full-resolution image.</summary>
    public void OpenPreview(string imagePath, string title)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();

        PreviewImage = bitmap;
        PreviewTitle = title;
        IsPreviewOpen = true;
    }

    [RelayCommand]
    private void ClosePreview()
    {
        IsPreviewOpen = false;
        PreviewImage = null;
    }

    [RelayCommand]
    private void RefreshBackground() => BackgroundImage = BackgroundImagePicker.PickRandom(Settings.AlbumPath);

    [RelayCommand]
    private void OpenSettings()
    {
        var viewModel = new SettingsViewModel(Settings);
        var window = new SettingsWindow { DataContext = viewModel, Owner = Application.Current.MainWindow };
        if (window.ShowDialog() == true)
        {
            ApplySettings(viewModel.ToAppSettings());
        }
    }

    private void ApplySettings(AppSettings newSettings)
    {
        _settingsService.Save(newSettings);
        Settings = newSettings;

        var (repository, importer) = BuildServices(newSettings);
        Library = new LibraryViewModel(repository, () => Settings);
        Device = new DeviceViewModel(repository, importer, () => Settings);
        WireEvents();

        _ = InitializeAsync();
    }

    private static (CatalogRepository Repository, SessionImporter Importer) BuildServices(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(settings.AlbumPath);
        }
        catch
        {
            // Album path unreachable (e.g. drive not mounted) — surfaced later when the Library/Device
            // tabs try to use it, instead of crashing the whole app on startup.
        }

        var options = CatalogRepository.CreateOptions(settings.AlbumPath);

        try
        {
            using var db = new Dwarf3DbContext(options);
            db.Database.Migrate();
        }
        catch
        {
            // Same as above.
        }

        var repository = new CatalogRepository(options);
        return (repository, new SessionImporter(repository));
    }
}

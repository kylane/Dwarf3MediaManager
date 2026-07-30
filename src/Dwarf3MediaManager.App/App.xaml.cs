using System.Windows;
using Dwarf3MediaManager.App.ViewModels;
using Dwarf3MediaManager.Core.Settings;

namespace Dwarf3MediaManager.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsService = new SettingsService();
        var mainViewModel = new MainViewModel(settingsService);

        var mainWindow = new MainWindow { DataContext = mainViewModel };
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}

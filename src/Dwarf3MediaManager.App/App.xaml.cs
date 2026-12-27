using System.Windows;
using System.Windows.Threading;
using Dwarf3MediaManager.App.ViewModels;
using Dwarf3MediaManager.App.Views;
using Dwarf3MediaManager.Core.Settings;

namespace Dwarf3MediaManager.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Closing the splash (e.g. Alt+F4) mustn't shut the app down before the main window exists.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var splash = new SplashWindow();
        splash.Show();

        // Opening and migrating the catalog is synchronous, so keep it off the UI thread.
        var settingsService = new SettingsService();
        var mainViewModel = await Task.Run(() => new MainViewModel(settingsService));

        splash.DataContext = mainViewModel.Library;
        await mainViewModel.Library.LoadCommand.ExecuteAsync(null);

        // Let the last status text paint before the first layout of every card blocks the UI thread.
        await Dispatcher.Yield(DispatcherPriority.Background);

        var mainWindow = new MainWindow { DataContext = mainViewModel };
        MainWindow = mainWindow;
        mainWindow.ContentRendered += (_, _) => splash.Close();
        mainWindow.Show();
        ShutdownMode = ShutdownMode.OnLastWindowClose;

        // The telescope tab has its own "Scanning..." state, so the window doesn't wait for it.
        await mainViewModel.Device.RefreshCommand.ExecuteAsync(null);
    }
}

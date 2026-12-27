using System.Windows;

namespace Dwarf3MediaManager.App.Views;

/// <summary>Shown while the library loads; its DataContext is the LibraryViewModel doing the loading.</summary>
public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
    }
}

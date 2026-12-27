using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Dwarf3MediaManager.App.Helpers;
using Dwarf3MediaManager.App.ViewModels;

namespace Dwarf3MediaManager.App.Views;

/// <summary>
/// Interaction logic for LibraryView.xaml
/// </summary>
public partial class LibraryView : UserControl
{
    public LibraryView()
    {
        InitializeComponent();
    }

    private void StarButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LibrarySessionItemViewModel item } element ||
            element.Tag is not string tagText ||
            !int.TryParse(tagText, out var clickedStar))
        {
            return;
        }

        // Clicking the star that already matches the current rating clears it back to zero.
        item.Rating = item.Rating == clickedStar ? 0 : clickedStar;
    }

    private void Thumbnail_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LibrarySessionItemViewModel item })
        {
            return;
        }

        var path = item.ResolveFullImagePath();
        if (path is null || !File.Exists(path))
        {
            return;
        }

        if (Window.GetWindow(this) is MainWindow { DataContext: MainViewModel mainViewModel })
        {
            mainViewModel.OpenPreview(path, item.TargetName);
        }
    }

    private void TagChip_DeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: LibrarySessionItemViewModel item } chip &&
            chip is System.Windows.Controls.ContentControl { Content: string tag })
        {
            item.RemoveTag(tag);
        }
    }

    private void TagInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter ||
            sender is not TextBox { DataContext: LibrarySessionItemViewModel item } textBox)
        {
            return;
        }

        item.AddTag(textBox.Text);
        textBox.Text = string.Empty;
    }

    private void AstroBinButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LibrarySessionItemViewModel item })
        {
            return;
        }

        // We don't have AstroBin API credentials wired up, so this opens the upload page and
        // reveals the session folder instead of actually uploading — a manual-drag-and-drop
        // shortcut rather than a real integration.
        TryStart(item.Session.ImportedPath);
        TryStart("https://app.astrobin.com/");
    }

    private async void MineralMoonButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: LibrarySessionItemViewModel item } &&
            DataContext is LibraryViewModel library)
        {
            await library.CreateMineralMoonAsync(item);
        }
    }

    private async void RemoveHeroButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: LibrarySessionItemViewModel item } &&
            DataContext is LibraryViewModel library)
        {
            await library.RemoveHeroImageAsync(item);
        }
    }

    private void OpenShareImageButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LibrarySessionItemViewModel item })
        {
            return;
        }

        if (!File.Exists(item.ShareImagePath))
        {
            if (DataContext is LibraryViewModel library)
            {
                library.ErrorMessage = "The share image is no longer there. Run Mineral moon again to remake it.";
            }

            return;
        }

        ShellFolderSelector.SelectInExplorer(item.ShareImagePath);
    }

    private void RevealInExplorer_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LibrarySessionItemViewModel item })
        {
            return;
        }

        // A bare "explorer.exe /select" here would silently ignore a target that doesn't exist
        // and fall back to the user's Home folder instead — surface that as a clear message
        // rather than letting the app appear to randomly jump to an unrelated folder.
        if (!Directory.Exists(item.Session.ImportedPath))
        {
            if (DataContext is LibraryViewModel libraryViewModel)
            {
                libraryViewModel.ErrorMessage =
                    $"Can't find \"{item.Session.DedupKey}\" on disk — its folder may have been moved, renamed, or replaced by a later capture.";
            }

            return;
        }

        // Opens the album folder with this session's subfolder pre-selected and scrolled into
        // view, rather than navigating into it — lets the user see it in context among the rest
        // of the library.
        ShellFolderSelector.SelectInExplorer(item.Session.ImportedPath);
    }

    private static void TryStart(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch
        {
            // Best-effort convenience action — nothing to recover if the shell can't open it.
        }
    }
}

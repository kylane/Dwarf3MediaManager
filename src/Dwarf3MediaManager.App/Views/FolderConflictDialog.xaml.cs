using System.Windows;

namespace Dwarf3MediaManager.App.Views;

public enum FolderConflictChoice
{
    Skip,
    Overwrite,
}

/// <summary>
/// Interaction logic for FolderConflictDialog.xaml
/// </summary>
public partial class FolderConflictDialog : Window
{
    public FolderConflictChoice Choice { get; private set; } = FolderConflictChoice.Skip;
    public bool ApplyToAll => ApplyToAllCheckBox.IsChecked == true;

    public FolderConflictDialog(string sessionFolderName)
    {
        InitializeComponent();
        MessageText.Text = $"A folder named \"{sessionFolderName}\" already exists in the album.";
    }

    private void Overwrite_Click(object sender, RoutedEventArgs e)
    {
        Choice = FolderConflictChoice.Overwrite;
        DialogResult = true;
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        Choice = FolderConflictChoice.Skip;
        DialogResult = true;
    }
}

using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Dwarf3MediaManager.App.Views;

/// <summary>
/// Interaction logic for ImagePreviewWindow.xaml
/// </summary>
public partial class ImagePreviewWindow : Window
{
    public ImagePreviewWindow(string imagePath, string title)
    {
        InitializeComponent();

        Title = title;
        TitleTextBlock.Text = title;

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
        bitmap.EndInit();
        PreviewImage.Source = bitmap;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => Close();

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}

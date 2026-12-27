using System.IO;
using System.Windows.Media.Imaging;

namespace Dwarf3MediaManager.App.Helpers;

public static class ThumbnailLoader
{
    public static BitmapImage? Load(string? path, int decodePixelWidth = 160)
    {
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache; // hero images are rewritten in place
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.DecodePixelWidth = decodePixelWidth;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            // Corrupt/unreadable image — thumbnail just stays blank rather than crashing the list.
            return null;
        }
    }
}

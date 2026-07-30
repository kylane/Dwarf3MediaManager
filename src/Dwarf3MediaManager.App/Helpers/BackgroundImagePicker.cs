using System.IO;
using System.Windows.Media.Imaging;

namespace Dwarf3MediaManager.App.Helpers;

public static class BackgroundImagePicker
{
    public static BitmapImage? PickRandom()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Backgrounds");
        if (!Directory.Exists(dir))
        {
            return null;
        }

        var files = Directory.GetFiles(dir, "*.jpg");
        if (files.Length == 0)
        {
            return null;
        }

        var chosen = files[Random.Shared.Next(files.Length)];
        return ThumbnailLoader.Load(chosen, decodePixelWidth: 1600);
    }
}

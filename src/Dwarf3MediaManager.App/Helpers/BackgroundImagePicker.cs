using System.IO;
using System.Windows.Media.Imaging;

namespace Dwarf3MediaManager.App.Helpers;

public static class BackgroundImagePicker
{
    /// <summary>
    /// Picks a random background from the bundled space-telescope images plus, when
    /// <paramref name="albumPath"/> is given, every imported session's own stacked.jpg —
    /// the user's own captures are just as good a background as stock NASA imagery.
    /// </summary>
    public static BitmapImage? PickRandom(string? albumPath = null)
    {
        var candidates = new List<string>();

        var bundledDir = Path.Combine(AppContext.BaseDirectory, "Backgrounds");
        if (Directory.Exists(bundledDir))
        {
            candidates.AddRange(Directory.GetFiles(bundledDir, "*.jpg"));
        }

        if (albumPath is not null && Directory.Exists(albumPath))
        {
            foreach (var sessionDir in Directory.EnumerateDirectories(albumPath))
            {
                var stacked = Path.Combine(sessionDir, "stacked.jpg");
                if (File.Exists(stacked))
                {
                    candidates.Add(stacked);
                }
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var chosen = candidates[Random.Shared.Next(candidates.Count)];
        return ThumbnailLoader.Load(chosen, decodePixelWidth: 1600);
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dwarf3MediaManager.Core.Tools;

/// <summary>The stacking/processing programs a session can be handed to.</summary>
public static class ExternalTools
{
    public const string AstroWizardExe = "AstroWizard.exe";
    public const string StackingWizardExe = "StackingWizard.exe";

    /// <summary>The path set in Settings, or else the copy sitting in the album folder.</summary>
    public static string ResolvePath(string? configuredPath, string albumPath, string exeName) =>
        string.IsNullOrWhiteSpace(configuredPath) ? Path.Combine(albumPath, exeName) : configuredPath;

    public static string StackingWizardSettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StackingWizard", "settings.json");

    /// <summary>
    /// StackingWizard takes no launch arguments, but its folder picker starts at "last_folder" in
    /// its settings file, so point that at the session. Every other setting is left as it was.
    /// </summary>
    public static void SetStackingWizardFolder(string settingsPath, string folder)
    {
        var settings = new JsonObject();
        if (File.Exists(settingsPath))
        {
            // A file we can't understand is left alone rather than overwritten.
            if (JsonNode.Parse(File.ReadAllText(settingsPath)) is not JsonObject existing)
            {
                return;
            }

            settings = existing;
        }

        var value = folder.Replace('\\', '/');
        settings["last_folder"] = value;
        settings["last_place"] = value;

        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}

namespace Dwarf3MediaManager.Core.Settings;

public class AppSettings
{
    /// <summary>Local "album" folder that holds every imported session plus the catalog database.</summary>
    public string AlbumPath { get; set; } = @"H:\Astro";

    /// <summary>Manual override for the Dwarf3 device root. Null/empty means auto-detect connected drives.</summary>
    public string? DevicePath { get; set; }

    /// <summary>AstroWizard.exe. Null/empty means the copy in the album folder.</summary>
    public string? AstroWizardPath { get; set; }

    /// <summary>StackingWizard.exe. Null/empty means the copy in the album folder.</summary>
    public string? StackingWizardPath { get; set; }
}

namespace Dwarf3MediaManager.Core.Sky;

/// <summary>
/// A small, hand-curated set of well-known common names for Messier/Caldwell/NGC deep-sky objects.
/// Deliberately conservative — only entries we're confident about, since a wrong common name is
/// worse than a missing one. Star catalog entries (HD/HIP) and comets are intentionally left out;
/// their catalog designation already reads as a plain identifier.
/// </summary>
public static class CommonNameCatalog
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["M1"] = "Crab Nebula",
        ["M8"] = "Lagoon Nebula",
        ["M11"] = "Wild Duck Cluster",
        ["M13"] = "Hercules Globular Cluster",
        ["M16"] = "Eagle Nebula",
        ["M17"] = "Omega Nebula",
        ["M20"] = "Trifid Nebula",
        ["M27"] = "Dumbbell Nebula",
        ["M31"] = "Andromeda Galaxy",
        ["M33"] = "Triangulum Galaxy",
        ["M42"] = "Orion Nebula",
        ["M45"] = "Pleiades",
        ["M51"] = "Whirlpool Galaxy",
        ["M57"] = "Ring Nebula",
        ["M63"] = "Sunflower Galaxy",
        ["M64"] = "Black Eye Galaxy",
        ["M65"] = "Leo Triplet",
        ["M66"] = "Leo Triplet",
        ["M81"] = "Bode's Galaxy",
        ["M82"] = "Cigar Galaxy",
        ["M83"] = "Southern Pinwheel Galaxy",
        ["M87"] = "Virgo A",
        ["M101"] = "Pinwheel Galaxy",
        ["M104"] = "Sombrero Galaxy",

        ["C14"] = "Double Cluster",
        ["C49"] = "Rosette Nebula",
        ["C63"] = "Helix Nebula",
        ["C77"] = "Centaurus A",
        ["C92"] = "Carina Nebula",
        ["C99"] = "Coalsack Nebula",

        ["NGC7000"] = "North America Nebula",
        ["NGC6960"] = "Western Veil Nebula",
        ["NGC6992"] = "Eastern Veil Nebula",
        ["NGC2244"] = "Rosette Cluster",
        ["NGC6188"] = "Fighting Dragons of Ara",
    };

    public static string? TryGetCommonName(string? targetName)
    {
        if (string.IsNullOrWhiteSpace(targetName))
        {
            return null;
        }

        var normalized = targetName.Replace(" ", "", StringComparison.Ordinal);
        return Names.GetValueOrDefault(normalized);
    }
}

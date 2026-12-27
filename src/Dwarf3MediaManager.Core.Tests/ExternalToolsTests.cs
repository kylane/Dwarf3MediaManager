using System.Text.Json.Nodes;
using Dwarf3MediaManager.Core.Tools;

namespace Dwarf3MediaManager.Core.Tests;

public sealed class ExternalToolsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dwarf3-tools-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Setting_the_folder_keeps_other_settings()
    {
        var path = Path.Combine(_root, "settings.json");
        File.WriteAllText(path, """{ "ui_scale": 1.0, "last_folder": "C:/old" }""");

        ExternalTools.SetStackingWizardFolder(path, @"H:\Astro\session one");

        var settings = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal("H:/Astro/session one", (string?)settings["last_folder"]);
        Assert.Equal(1.0, (double)settings["ui_scale"]!);
    }

    [Theory]
    [InlineData(null, @"H:\Astro\AstroWizard.exe")]
    [InlineData("", @"H:\Astro\AstroWizard.exe")]
    [InlineData(@"C:\Tools\aw.exe", @"C:\Tools\aw.exe")]
    public void Configured_path_wins_over_the_album_copy(string? configured, string expected) =>
        Assert.Equal(expected, ExternalTools.ResolvePath(configured, @"H:\Astro", ExternalTools.AstroWizardExe));
}

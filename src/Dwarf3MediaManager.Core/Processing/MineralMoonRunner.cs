using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Dwarf3MediaManager.Core.Processing;

/// <summary>A failure with a message meant to be shown to the user as is.</summary>
public class MineralMoonException(string message) : Exception(message);

public record MineralMoonResult(string HeroImagePath, IReadOnlyList<string> Warnings);

/// <summary>Runs tools/mineral-moon/mineral_moon.py on a session's stack.</summary>
public static class MineralMoonRunner
{
    /// <summary>Subfolder of the session folder that holds everything the script writes.</summary>
    public const string OutputFolderName = "mineral";

    private static readonly (string FileName, string[] Arguments)[] PythonCandidates =
    [
        ("py", ["-3"]),
        ("python", []),
    ];

    public static bool IsMoonTarget(string? targetName) =>
        targetName?.Contains("Moon", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Where the script puts the 2x upscale meant for sharing. It may not exist.</summary>
    public static string GetShareImagePath(string sessionDir) =>
        Path.Combine(sessionDir, OutputFolderName, "share.png");

    public static string? FindStack(string sessionDir) =>
        Directory.Exists(sessionDir)
            ? Directory.EnumerateFiles(sessionDir, "stacked-16_*.fits").Order().LastOrDefault()
            : null;

    public static async Task<MineralMoonResult> RunAsync(string sessionDir, string scriptPath)
    {
        var stack = FindStack(sessionDir)
            ?? throw new MineralMoonException("This session has no stacked-16 FITS file.");
        var requirements = Path.Combine(Path.GetDirectoryName(scriptPath)!, "requirements.txt");
        var python = await FindPythonAsync()
            ?? throw new MineralMoonException(
                "Python 3 wasn't found. Install it from python.org, then run: " +
                $"py -3 -m pip install -r \"{requirements}\"");

        var outputDir = Path.Combine(sessionDir, OutputFolderName);
        var hero = Path.Combine(outputDir, "hero.jpg");

        List<string> arguments = [.. python.Arguments, scriptPath, stack];
        var detail = Path.ChangeExtension(stack, ".png");
        if (File.Exists(detail))
        {
            arguments.AddRange(["--detail", detail]);
        }

        arguments.AddRange(["--out", outputDir, "--hero", hero]);

        var (exitCode, output, error) = await RunProcessAsync(python.FileName, arguments);
        if (exitCode != 0)
        {
            if (error.Contains("ModuleNotFoundError") || error.Contains("ImportError"))
            {
                var command = string.Join(' ', [python.FileName, .. python.Arguments]);
                throw new MineralMoonException(
                    "A Python package is missing. Run: " +
                    $"{command} -m pip install -r \"{requirements}\"");
            }

            // The last line is the reason, both for sys.exit messages and for tracebacks.
            throw new MineralMoonException(Lines(error).LastOrDefault() ?? $"The script exited with code {exitCode}.");
        }

        if (!File.Exists(hero))
        {
            throw new MineralMoonException("The script finished but didn't write an image.");
        }

        var warnings = Lines(output)
            .Where(line => line.StartsWith("WARNING:", StringComparison.Ordinal))
            .Select(line => line["WARNING:".Length..].Trim())
            .ToList();
        return new MineralMoonResult(hero, warnings);
    }

    private static string[] Lines(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static async Task<(string FileName, string[] Arguments)?> FindPythonAsync()
    {
        foreach (var candidate in PythonCandidates)
        {
            try
            {
                // Running it is the only reliable test: the Microsoft Store "python" stub exists but fails.
                var (exitCode, _, _) = await RunProcessAsync(candidate.FileName, [.. candidate.Arguments, "-c", "import sys"]);
                if (exitCode == 0)
                {
                    return candidate;
                }
            }
            catch (Win32Exception)
            {
                // Not on PATH — try the next one.
            }
        }

        return null;
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunProcessAsync(
        string fileName, IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output, await error);
    }
}

using System.IO;
using System.Runtime.InteropServices;

namespace Dwarf3MediaManager.App.Helpers;

/// <summary>
/// Reveals a folder in File Explorer via the shell's SHOpenFolderAndSelectItems API rather than
/// "explorer.exe /select,&lt;path&gt;". The command-line form does select the target, but in a long
/// folder listing (sorted by copy date rather than name) it often fails to scroll the selection into
/// view, which looks indistinguishable from doing nothing. This API is what Explorer itself uses
/// internally and reliably brings the selection on-screen.
/// </summary>
public static class ShellFolderSelector
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string name, IntPtr bindingContext, out IntPtr pidl, uint sfgaoIn, out uint psfgaoOut);

    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(IntPtr pidlFolder, uint cidl, [In] IntPtr[]? apidl, uint dwFlags);

    [DllImport("shell32.dll")]
    private static extern void ILFree(IntPtr pidl);

    /// <summary>Opens the parent of <paramref name="path"/> in Explorer with that item selected and scrolled into view.</summary>
    public static void SelectInExplorer(string path)
    {
        var parentPath = Path.GetDirectoryName(path);
        if (parentPath is null)
        {
            return;
        }

        var folderPidl = IntPtr.Zero;
        var itemPidl = IntPtr.Zero;
        try
        {
            if (SHParseDisplayName(parentPath, IntPtr.Zero, out folderPidl, 0, out _) != 0 || folderPidl == IntPtr.Zero)
            {
                return;
            }

            if (SHParseDisplayName(path, IntPtr.Zero, out itemPidl, 0, out _) != 0 || itemPidl == IntPtr.Zero)
            {
                return;
            }

            SHOpenFolderAndSelectItems(folderPidl, 1, [itemPidl], 0);
        }
        catch
        {
            // Best-effort convenience action — nothing to recover if the shell call fails.
        }
        finally
        {
            if (folderPidl != IntPtr.Zero)
            {
                ILFree(folderPidl);
            }

            if (itemPidl != IntPtr.Zero)
            {
                ILFree(itemPidl);
            }
        }
    }
}

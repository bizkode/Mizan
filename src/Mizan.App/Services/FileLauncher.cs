using System.Diagnostics;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.App.Services;

/// <summary>Opens files and folders with Windows (the PDF viewer, Explorer).</summary>
public sealed class FileLauncher : IFileLauncher
{
    public void OpenFile(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { /* no program is registered for this file type: the file is saved anyway */ }
    }

    /// <summary>Opens a web page or a new e-mail. Only https and mailto links are accepted (nothing else is ever started from a link).</summary>
    public void OpenUrl(string url)
    {
        bool allowed = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
        if (!allowed) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { /* no mail program or browser is set up: the address is shown in the window as well */ }
    }

    public void RevealFile(string path)
    {
        try
        {
            if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
            else Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
        }
        catch { }
    }
}

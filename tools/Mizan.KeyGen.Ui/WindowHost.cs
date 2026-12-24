using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Mizan.KeyTool.ViewModels;

namespace Mizan.KeyGen.Ui;

/// <summary>What only a window can do for the key maker: folder dialogs, the clipboard and the file manager.</summary>
public sealed class WindowHost : IKeyMakerHost
{
    readonly Window window;

    public WindowHost(Window window) { this.window = window; }

    public async Task<string?> PickFolderAsync(string title, string? startFolder)
    {
        var options = new FolderPickerOpenOptions { Title = title, AllowMultiple = false };
        if (startFolder != null && Directory.Exists(startFolder))
            options.SuggestedStartLocation = await window.StorageProvider.TryGetFolderFromPathAsync(new Uri(Path.GetFullPath(startFolder)));

        var folders = await window.StorageProvider.OpenFolderPickerAsync(options);
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

#pragma warning disable CS0618   // the text helpers are marked "old" in Avalonia 11.3 but still work and are the simplest calls
    public async Task CopyTextAsync(string text)
    {
        var clipboard = window.Clipboard;
        if (clipboard != null) await clipboard.SetTextAsync(text);
    }

    public async Task<string?> ReadClipboardTextAsync()
    {
        var clipboard = window.Clipboard;
        return clipboard == null ? null : await clipboard.GetTextAsync();
    }
#pragma warning restore CS0618

    public void OpenFolder(string path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true }); }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }
}

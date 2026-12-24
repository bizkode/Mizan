namespace Mizan.KeyTool.ViewModels;

/// <summary>What the key maker needs from the window: dialogs, the clipboard and the file manager. The window implements it; tests use a fake.</summary>
public interface IKeyMakerHost
{
    /// <summary>Lets the seller pick a folder; null when they cancel.</summary>
    Task<string?> PickFolderAsync(string title, string? startFolder);

    Task CopyTextAsync(string text);

    /// <summary>The text on the clipboard, or null when there is none.</summary>
    Task<string?> ReadClipboardTextAsync();

    /// <summary>Opens the folder in the file manager.</summary>
    void OpenFolder(string path);
}

using Avalonia.Controls;
using Avalonia.Input.Platform;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.App.Services;

/// <summary>The Windows clipboard, reached through the main window (copy the machine code, paste an activation key).</summary>
public sealed class AvaloniaClipboardService : IClipboardService
{
    readonly Func<Window?> owner;

    public AvaloniaClipboardService(Func<Window?> ownerWindow) { owner = ownerWindow; }

#pragma warning disable CS0618   // the text helpers are marked "old" in Avalonia 11.3 but still work and are the simplest calls
    public async Task SetTextAsync(string text)
    {
        try
        {
            var clipboard = owner()?.Clipboard;
            if (clipboard != null) await clipboard.SetTextAsync(text);
        }
        catch { /* the clipboard is locked by another program for a moment: the user can simply press the button again */ }
    }

    public async Task<string?> GetTextAsync()
    {
        try
        {
            var clipboard = owner()?.Clipboard;
            return clipboard == null ? null : await clipboard.GetTextAsync();
        }
        catch { return null; }
    }
#pragma warning restore CS0618
}

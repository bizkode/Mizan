using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Mizan.App.Views.Dialogs;
using Mizan.Core.Localization;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.App.Services;

/// <summary>Message boxes and the "Save as" window, shown on top of the main window.</summary>
public sealed class AvaloniaDialogService : IDialogService
{
    readonly Func<Window?> owner;

    /// <param name="ownerWindow">Gives the main window (it does not exist yet when the services are created).</param>
    public AvaloniaDialogService(Func<Window?> ownerWindow) { owner = ownerWindow; }

    public async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new DialogWindow(title, message, Localizer.Instance.Get("common.ok"), null, false);
        await Show<bool>(dialog);
    }

    public async Task<bool> ConfirmAsync(string title, string message, string yesText, string noText)
    {
        var dialog = new DialogWindow(title, message, yesText, noText, false);
        return await Show<bool>(dialog);
    }

    public async Task<string?> PromptTextAsync(string title, string message, string okText, string cancelText)
    {
        var dialog = new DialogWindow(title, message, okText, cancelText, true);
        return await Show<string?>(dialog);
    }

    public async Task<string?> PickSaveFileAsync(string title, string suggestedName, string extension, string filterName)
    {
        Window? window = owner();
        if (window == null) return null;

        string ext = extension.TrimStart('.');
        IStorageFile? file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = ext,
            ShowOverwritePrompt = true,
            FileTypeChoices = new[] { new FilePickerFileType(filterName) { Patterns = new[] { "*." + ext } } }
        });
        string? path = file?.TryGetLocalPath();
        if (path != null && !path.EndsWith("." + ext, StringComparison.OrdinalIgnoreCase)) path += "." + ext;
        return path;
    }

    public async Task<string?> PickOpenFileAsync(string title, string filterName, IReadOnlyList<string> extensions)
    {
        Window? window = owner();
        if (window == null) return null;

        IReadOnlyList<IStorageFile> files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType(filterName) { Patterns = extensions.Select(e => "*." + e.TrimStart('.')).ToArray() } }
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    async Task<T?> Show<T>(DialogWindow dialog)
    {
        Window? window = owner();
        if (window == null) return default;
        return await dialog.ShowDialog<T?>(window);
    }
}

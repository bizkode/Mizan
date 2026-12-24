using Mizan.Core.Receipts;
using Mizan.Core.Settings;

namespace Mizan.ViewModels.Infrastructure;

/// <summary>Things only the operating system can do. The App project implements them; tests use fakes.</summary>
public interface IDialogService
{
    Task ShowMessageAsync(string title, string message);
    /// <summary>Yes / No question. Returns true for yes.</summary>
    Task<bool> ConfirmAsync(string title, string message, string yesText, string noText);
    /// <summary>Asks for one line of text (e.g. the reason for voiding a ticket). null = cancelled.</summary>
    Task<string?> PromptTextAsync(string title, string message, string okText, string cancelText);
    /// <summary>"Save as" dialog. null = cancelled.</summary>
    Task<string?> PickSaveFileAsync(string title, string suggestedName, string extension, string filterName);
    /// <summary>"Open" dialog for one file with one of the given extensions (e.g. "jpg", "png"). null = cancelled.</summary>
    Task<string?> PickOpenFileAsync(string title, string filterName, IReadOnlyList<string> extensions);
}

/// <summary>Turns a picture file chosen by the user into the logo printed on receipts.</summary>
public interface ILogoImages
{
    /// <summary>
    /// Reads a JPG or PNG file, puts it on a white background, shrinks it to receipt size and returns it as JPEG bytes.
    /// null when the file is not a picture that can be read.
    /// </summary>
    byte[]? ToReceiptLogo(string path);
}

public interface IReceiptPrinter
{
    /// <summary>Names of the printers installed on this PC.</summary>
    IReadOnlyList<string> GetPrinterNames();
    /// <summary>Prints the two copies (dealer + driver) the way the settings say (A4 page or 80 mm roll).</summary>
    Task PrintAsync(ReceiptModel receipt, AppSettings settings);
    /// <summary>
    /// Prints several receipts, each ONCE and without a "dealer / driver copy" caption: two per A4 page (with a wide tear gap),
    /// or one per slip on an 80 mm roll.
    /// </summary>
    Task PrintBatchAsync(IReadOnlyList<ReceiptModel> receipts, AppSettings settings);
}

public interface IFileLauncher
{
    /// <summary>Opens a file with its default program (e.g. a PDF viewer).</summary>
    void OpenFile(string path);
    /// <summary>Shows the file in Explorer.</summary>
    void RevealFile(string path);
    /// <summary>Opens a web page (https) or a new e-mail (mailto) in the default program.</summary>
    void OpenUrl(string url);
}

/// <summary>The Windows clipboard (copy the machine code, paste an activation key).</summary>
public interface IClipboardService
{
    Task SetTextAsync(string text);
    /// <summary>The text on the clipboard, or null when there is none.</summary>
    Task<string?> GetTextAsync();
}

/// <summary>Runs an action on the screen's own thread (serial data arrives on another thread).</summary>
public interface IUiDispatcher
{
    void Post(Action action);
}

/// <summary>Loads the fonts and the logo needed to draw PDFs.</summary>
public interface IPdfAssets
{
    Core.Pdf.PdfFontSet Fonts { get; }
    byte[]? LogoJpeg { get; }
}

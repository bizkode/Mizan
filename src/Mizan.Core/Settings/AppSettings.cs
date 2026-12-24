using Mizan.Core.Localization;

namespace Mizan.Core.Settings;

public enum PrintMode { A4, Receipt80mm }

public enum ThemeChoice { Light, Dark }

/// <summary>What the person who runs the program can change about THIS computer (stored in settings.json, not in the database).</summary>
public sealed class AppSettings
{
    public AppLanguage Language { get; set; } = AppLanguage.English;
    public ThemeChoice Theme { get; set; } = ThemeChoice.Light;

    public SerialSettings Serial { get; set; } = new();
    public ScaleReadingSettings Reading { get; set; } = new();

    public PrintMode PrintMode { get; set; } = PrintMode.A4;
    /// <summary>"" = the Windows default printer.</summary>
    public string PrinterName { get; set; } = "";
    /// <summary>Language of the printed receipt. Receipts stay in English by default whatever the screen language is.</summary>
    public AppLanguage ReceiptLanguage { get; set; } = AppLanguage.English;
    /// <summary>Offer to print right after a ticket is completed.</summary>
    public bool PrintAfterSave { get; set; } = true;

    public AppSettings Clone() => new()
    {
        Language = Language,
        Theme = Theme,
        Serial = Serial.Clone(),
        Reading = Reading.Clone(),
        PrintMode = PrintMode,
        PrinterName = PrinterName,
        ReceiptLanguage = ReceiptLanguage,
        PrintAfterSave = PrintAfterSave
    };

    public AppSettings Normalize()
    {
        Serial = (Serial ?? new SerialSettings()).Normalize();
        Reading = (Reading ?? new ScaleReadingSettings()).Normalize();
        PrinterName ??= "";
        if (!Enum.IsDefined(Language)) Language = AppLanguage.English;
        if (!Enum.IsDefined(ReceiptLanguage)) ReceiptLanguage = AppLanguage.English;
        if (!Enum.IsDefined(Theme)) Theme = ThemeChoice.Light;
        if (!Enum.IsDefined(PrintMode)) PrintMode = PrintMode.A4;
        return this;
    }
}

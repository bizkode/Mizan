using System.ComponentModel;
using System.Globalization;

namespace Mizan.Core.Localization;

public enum AppLanguage { English, Amharic }

/// <summary>Looks up UI text by key. Anything that shows text (screens, receipts, reports, errors) uses this.</summary>
public interface ITranslator
{
    AppLanguage Language { get; }
    string Get(string key);
    string Format(string key, params object[] args);
}

/// <summary>A translator locked to one language (e.g. English for a receipt printed while the UI is Amharic).</summary>
public sealed class FixedTranslator : ITranslator
{
    public AppLanguage Language { get; }
    public FixedTranslator(AppLanguage language) { Language = language; }

    public string Get(string key) => Strings.Lookup(Language, key);

    public string Format(string key, params object[] args)
    {
        string text = Get(key);
        if (args == null || args.Length == 0) return text;
        try { return string.Format(CultureInfo.InvariantCulture, text, args); }
        catch (FormatException) { return text; }
    }
}

/// <summary>
/// The language the user picked. The indexer raises change notifications, so every bound text on screen
/// switches language instantly (no restart).
/// </summary>
public sealed class Localizer : INotifyPropertyChanged, ITranslator
{
    public static Localizer Instance { get; } = new Localizer();
    public static ITranslator English { get; } = new FixedTranslator(AppLanguage.English);
    public static ITranslator Amharic { get; } = new FixedTranslator(AppLanguage.Amharic);

    public static ITranslator For(AppLanguage language) => language == AppLanguage.Amharic ? Amharic : English;

    AppLanguage language = AppLanguage.English;

    public event PropertyChangedEventHandler? PropertyChanged;

    public AppLanguage Language
    {
        get => language;
        set
        {
            if (language == value) return;
            language = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));   // every [key] binding refreshes
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        }
    }

    public string this[string key] => Get(key);

    public string Get(string key) => Strings.Lookup(language, key);

    public string Format(string key, params object[] args) => For(language).Format(key, args);

    public static string Code(AppLanguage l) => l == AppLanguage.Amharic ? "am" : "en";
    public static AppLanguage FromCode(string? code) =>
        string.Equals(code, "am", StringComparison.OrdinalIgnoreCase) ? AppLanguage.Amharic : AppLanguage.English;
}

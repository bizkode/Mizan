namespace Mizan.Core.Localization;

/// <summary>
/// Every piece of text the program shows, in English and Amharic, side by side.
/// Each area of the program has its own file (Strings.Errors.cs, Strings.Receipt.cs, ...) that adds its rows;
/// writing English and Amharic on the same line means a missing translation is impossible by construction.
/// </summary>
public static partial class Strings
{
    static readonly Dictionary<string, (string En, string Am)> Table = Build();

    /// <summary>Text for a key. An unknown key is returned as the key itself so the gap is visible (and caught by the self-check).</summary>
    public static string Lookup(AppLanguage language, string key)
    {
        if (!Table.TryGetValue(key, out var row)) return key;
        return language == AppLanguage.Amharic ? row.Am : row.En;
    }

    public static bool Has(string key) => Table.ContainsKey(key);
    public static IEnumerable<string> Keys => Table.Keys;
    public static (string En, string Am) Row(string key) => Table[key];

    static Dictionary<string, (string En, string Am)> Build()
    {
        var t = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        AddErrors(t);
        AddReceipt(t);
        AddCommon(t);
        AddNavigation(t);
        AddLogin(t);
        AddWeighing(t);
        AddLive(t);
        AddReports(t);
        AddHistory(t);
        AddMasterData(t);
        AddSettings(t);
        AddUi(t);
        AddLicense(t);
        AddFees(t);
        return t;
    }

    /// <summary>One row: key, English, Amharic. A duplicate key is a programming error and fails at start-up.</summary>
    static void Add(Dictionary<string, (string En, string Am)> t, string key, string en, string am) => t.Add(key, (en, am));
}

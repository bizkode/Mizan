using System.Globalization;
using System.Text;

namespace Mizan.Core.Common;

public static class TextUtil
{
    /// <summary>Trim + collapse inner whitespace. Returns null for empty input.</summary>
    public static string? Clean(string? s)
    {
        if (s == null) return null;
        var sb = new StringBuilder();
        bool space = false;
        foreach (char c in s.Trim())
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c)) { space = true; continue; }
            if (space && sb.Length > 0) sb.Append(' ');
            space = false;
            sb.Append(c);
        }
        return sb.Length == 0 ? null : sb.ToString();
    }

    /// <summary>License plates are stored upper-case with single spaces ("aa  12345" -> "AA 12345").</summary>
    public static string? Plate(string? s)
    {
        string? c = Clean(s);
        return c?.ToUpperInvariant();
    }

    /// <summary>Weight as it appears everywhere: whole kg without separators, decimals only if present.</summary>
    public static string Kg(double v)
    {
        double r = Math.Round(v, 3);
        if (Math.Abs(r - Math.Round(r)) < 0.0005)
            return Math.Round(r).ToString("0", CultureInfo.InvariantCulture);
        return r.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static string Kg(double? v) => v.HasValue ? Kg(v.Value) : "";

    /// <summary>Currency for display / PDF ("1,250.00").</summary>
    public static string Money(decimal v) => v.ToString("#,##0.00", CultureInfo.InvariantCulture);

    /// <summary>Currency for CSV, no thousands separator ("1250.00").</summary>
    public static string MoneyRaw(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>True when the text contains Ethiopic (Amharic) characters - used to pick a font that can draw them.</summary>
    public static bool HasEthiopic(string? s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        foreach (char c in s)
            if ((c >= 'ሀ' && c <= '᎟') || (c >= 'ⶀ' && c <= '⷟') || (c >= '꬀' && c <= '꬯'))
                return true;
        return false;
    }
}

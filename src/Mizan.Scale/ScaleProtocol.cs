using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Mizan.Scale;

/// <summary>
/// Parsing helpers for the lines a weighbridge indicator sends over RS-232 (the same rules the program always used).
/// No serial port and no UI in here, so it can be tested on its own.
/// </summary>
public static class ScaleProtocol
{
    /// <summary>
    /// What the indicator sends when its PRINT key is pressed. A received line is compared with this list
    /// (case-insensitive, control characters and spaces removed).
    /// </summary>
    public static readonly string[] PrintTriggers = { "PRINT", "PRN", "PRT", "P" };

    static readonly Regex NumberOnly = new(@"^[\+\-]?\d+(\.\d+)?$");
    static readonly Regex NumberAnywhere = new(@"[\+\-]?\d+(\.\d+)?");
    static readonly Regex AlibiRx = new(@"ALIBI\s*[:=#]?\s*(\d{1,12})", RegexOptions.IgnoreCase);

    /// <summary>An explicit motion flag if the indicator sends one ("ST,GS,+001250kg" = stable, "US,GS,..." = unstable).</summary>
    public static ScaleStability GetStability(string? rawLine)
    {
        if (string.IsNullOrEmpty(rawLine)) return ScaleStability.Unknown;
        string t = rawLine.TrimStart();
        if (t.StartsWith("ST,", StringComparison.OrdinalIgnoreCase)) return ScaleStability.Stable;
        if (t.StartsWith("US,", StringComparison.OrdinalIgnoreCase)) return ScaleStability.Unstable;
        return ScaleStability.Unknown;
    }

    /// <summary>Alibi number if a line carries one ("ALIBI:123" / "ALIBI 123"); otherwise null.</summary>
    public static long? ExtractAlibi(string? rawLine)
    {
        if (string.IsNullOrEmpty(rawLine)) return null;
        Match m = AlibiRx.Match(rawLine);
        if (m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out long n)) return n;
        return null;
    }

    /// <summary>Parses text returned by <see cref="ExtractWeight"/> ("+001250", "12.5") into kilograms.</summary>
    public static bool TryParseWeightKg(string? text, out double kg)
    {
        kg = 0;
        if (!IsNumericWeight(text)) return false;
        return double.TryParse(text!.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                               CultureInfo.InvariantCulture, out kg);
    }

    /// <summary>True if the text is a plain signed number such as "1250", "+001250" or "12.5".</summary>
    public static bool IsNumericWeight(string? s) => !string.IsNullOrEmpty(s) && NumberOnly.IsMatch(s.Trim());

    /// <summary>True if one received line is a "print" request from the indicator.</summary>
    public static bool IsPrintCommand(string? line)
    {
        if (string.IsNullOrEmpty(line)) return false;
        var sb = new StringBuilder();
        foreach (char c in line)
            if (!char.IsControl(c) && !char.IsWhiteSpace(c)) sb.Append(char.ToUpperInvariant(c));

        string clean = sb.ToString();
        if (clean.Length == 0) return false;
        foreach (string t in PrintTriggers)
            if (clean == t) return true;
        return clean.Contains("PRINT");   // e.g. "<PRINT>" or "CMD:PRINT"
    }

    /// <summary>
    /// Pulls the weight out of one line: the last 6 characters of a 7+ character line (classic fixed format),
    /// otherwise the first number found ("1250 kg", "ST,GS,+001250kg"). "" when the line holds no number ("OL", "ERR").
    /// </summary>
    public static string ExtractWeight(string? rawLine)
    {
        if (rawLine == null) return "";
        string trimmed = rawLine.Trim();
        string val = rawLine.Length >= 7 ? rawLine.Substring(rawLine.Length - 6, 6) : trimmed;
        if (!IsNumericWeight(val))
        {
            Match m = NumberAnywhere.Match(trimmed);
            if (m.Success) val = m.Value;
        }
        return IsNumericWeight(val) ? val : "";
    }
}

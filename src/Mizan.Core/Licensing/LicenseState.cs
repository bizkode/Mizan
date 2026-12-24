using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Mizan.Core.Licensing;

/// <summary>What the program remembers about the trial and the installed key.</summary>
public sealed class LicenseState
{
    /// <summary>Goes up with every save; when the copies disagree the highest one is the current one.</summary>
    public int Revision { get; set; }

    public DateTime TrialStart { get; set; }
    /// <summary>Weighed tickets in the database when the trial started (tickets after that count against the trial).</summary>
    public int BaselineTickets { get; set; }
    /// <summary>Trial length in hours; 0 = the trial is not limited by time. Set by the Agent.</summary>
    public int TrialHours { get; set; } = LicenseDefaults.TrialHours;
    /// <summary>Trial length in completed tickets; 0 = not limited by ticket count. Set by the Agent.</summary>
    public int TrialTickets { get; set; } = LicenseDefaults.TrialTickets;

    /// <summary>The latest time the program has seen. Time never runs backwards for the licence: putting the PC clock back does not help.</summary>
    public DateTime LastSeen { get; set; }

    /// <summary>The activation key text, when one was entered.</summary>
    public string? Key { get; set; }
}

public static class LicenseDefaults
{
    public const int TrialHours = 72;
    public const int TrialTickets = 50;
    public const int MaxTrialHours = 24 * 365 * 5;
    public const int MaxTrialTickets = 1_000_000;
}

/// <summary>
/// Where the state is kept. The same text is written to several places, so removing one copy does not restart the trial;
/// each copy carries a checksum, so editing it by hand is noticed. (This keeps honest users honest; it is not copy protection
/// against a determined programmer.)
/// </summary>
public interface ILicenseStorage
{
    /// <summary>The text of every copy, null for a copy that does not exist.</summary>
    IReadOnlyList<string?> ReadAll();
    /// <summary>Writes the text to every place it can; returns how many worked.</summary>
    int WriteAll(string text);
}

public sealed class FileLicenseStorage : ILicenseStorage
{
    readonly string[] paths;
    public FileLicenseStorage(params string[] paths) { this.paths = paths; }

    public IReadOnlyList<string?> ReadAll()
    {
        var result = new List<string?>();
        foreach (string path in paths)
        {
            try { result.Add(File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null); }
            catch { result.Add(""); }   // unreadable counts as "there but damaged"
        }
        return result;
    }

    public int WriteAll(string text)
    {
        int written = 0;
        foreach (string path in paths)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, text, Encoding.UTF8);
                written++;
            }
            catch { /* a place that cannot be written (rights, read-only disk) is skipped; the others still hold the state */ }
        }
        return written;
    }
}

/// <summary>Turns a <see cref="LicenseState"/> into protected text and back.</summary>
public static class LicenseStateCodec
{
    static readonly byte[] MacKey = SHA256.HashData(Encoding.UTF8.GetBytes("Mizan|licence-state|v1"));

    public static string Serialize(LicenseState state)
    {
        string body = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(state));
        return body + "\n" + Mac(body);
    }

    /// <summary>The state, or null when the text is not a state file or its checksum is wrong.</summary>
    public static LicenseState? TryParse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string[] parts = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return null;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Mac(parts[0])), Encoding.ASCII.GetBytes(parts[1]))) return null;
        try { return JsonSerializer.Deserialize<LicenseState>(Convert.FromBase64String(parts[0])); }
        catch { return null; }
    }

    static string Mac(string body) => Convert.ToHexString(HMACSHA256.HashData(MacKey, Encoding.ASCII.GetBytes(body)));
}

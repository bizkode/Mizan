namespace Mizan.Core.Domain;

/// <summary>
/// The kinds of truck that pay their own weighing fee. The four named types have an icon; "other" is every truck without one
/// (it pays the company's standard fee). The code is what the database stores; the name shown comes from the language file.
/// </summary>
public static class TruckTypes
{
    public const string Isuzu = "ISUZU";
    public const string IsuzuFsr = "ISUZU_FSR";
    public const string Container = "CONTAINER";
    public const string SinoTrailer = "SINO_TRAILER";
    public const string Other = "OTHER";

    /// <summary>The types that have an icon and a fee of their own, in the order the screens show them.</summary>
    public static readonly IReadOnlyList<string> WithIcon = new[] { Isuzu, IsuzuFsr, Container, SinoTrailer };

    /// <summary>Every type a ticket can have, in screen order (the icon types, then "other").</summary>
    public static readonly IReadOnlyList<string> All = new[] { Isuzu, IsuzuFsr, Container, SinoTrailer, Other };

    public static bool IsKnown(string? type) => type != null && All.Contains(type);

    /// <summary>The upper-case code for known text, or null for empty or unknown text.</summary>
    public static string? Normalize(string? type)
    {
        string? t = type?.Trim().ToUpperInvariant();
        return IsKnown(t) ? t : null;
    }

    /// <summary>Language-file key of the full name ("Isuzu FSR").</summary>
    public static string NameKey(string? type) => type switch
    {
        Isuzu => "truck.isuzu",
        IsuzuFsr => "truck.isuzu_fsr",
        Container => "truck.container",
        SinoTrailer => "truck.sino_trailer",
        Other => "truck.other",
        _ => "truck.none"
    };

    /// <summary>Language-file key of the short name under the icon on the weighing screen.</summary>
    public static string ShortKey(string? type) => type switch
    {
        Isuzu => "truck.isuzu_short",
        IsuzuFsr => "truck.isuzu_fsr_short",
        Container => "truck.container_short",
        SinoTrailer => "truck.sino_trailer_short",
        Other => "truck.other_short",
        _ => "truck.none"
    };
}

/// <summary>The weighing fee (ETB) of every truck type. Built by the master-data service; an unknown or empty type pays nothing.</summary>
public sealed class FeeSchedule
{
    readonly Dictionary<string, decimal> fees;

    public FeeSchedule(IDictionary<string, decimal> fees) { this.fees = new Dictionary<string, decimal>(fees); }

    /// <summary>The fee of one type (0 for an unknown one).</summary>
    public decimal For(string? truckType) => truckType != null && fees.TryGetValue(truckType, out decimal v) ? v : 0m;

    public IReadOnlyDictionary<string, decimal> All => fees;
}

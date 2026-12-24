using System.Globalization;

namespace Mizan.Core.Common;

/// <summary>Source of "now". Everything that stamps a time goes through this, so tests can fake it.</summary>
public interface IClock
{
    DateTime Now { get; }
}

/// <summary>
/// The company is in Ethiopia: every timestamp is GMT+3, no matter which time zone (or wrong clock zone)
/// the Windows PC is set to. Computed from UTC + 3 hours, so it needs no time-zone database.
/// </summary>
public sealed class EthiopiaClock : IClock
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(3);

    public DateTime Now => DateTime.SpecifyKind(DateTime.UtcNow + Offset, DateTimeKind.Unspecified);
}

/// <summary>The only place date/time text formats are defined: 12-hour clock with AM/PM everywhere.</summary>
public static class TimeFormat
{
    public const string DateTimePattern = "dd/MM/yyyy hh:mm tt";   // 30/11/2026 09:56 PM
    public const string DatePattern = "dd/MM/yyyy";
    public const string TimePattern = "hh:mm tt";                   // 09:56 PM
    public const string ClockPattern = "hh:mm:ss tt";               // 09:56:31 PM
    public const string FileStampPattern = "yyyyMMdd_hhmmss_tt";

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string DateTime(DateTime v) => v.ToString(DateTimePattern, Inv);
    public static string DateTime(DateTime? v) => v.HasValue ? DateTime(v.Value) : "";
    public static string Date(DateTime v) => v.ToString(DatePattern, Inv);
    public static string Time(DateTime v) => v.ToString(TimePattern, Inv);
    public static string Clock(DateTime v) => v.ToString(ClockPattern, Inv);
    public static string FileStamp(DateTime v) => v.ToString(FileStampPattern, Inv);
}

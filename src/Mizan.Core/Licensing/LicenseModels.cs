namespace Mizan.Core.Licensing;

/// <summary>
/// The paid features. While the free trial runs (or a licence is active) they all work; afterwards each one shows a lock
/// and asks for an activation key. Everything that is not listed here (weighing, tickets, reports on screen, printing one
/// receipt, user accounts, company details) always works.
/// </summary>
public enum PaidFeature
{
    /// <summary>Select several receipts and export them as one PDF, or print them, one copy each.</summary>
    BatchReceipts,
    /// <summary>Save a single receipt as a PDF file.</summary>
    ReceiptPdf,
    /// <summary>Export the report list as a CSV file.</summary>
    ExportCsv,
    /// <summary>Export the report list as a PDF report.</summary>
    ExportPdf,
    /// <summary>Back up the database.</summary>
    Backup,
    /// <summary>The Customers, Materials, Vehicles and Places pages.</summary>
    MasterData,
    /// <summary>Serial port monitoring and scale configuration.</summary>
    SerialConfig,
    /// <summary>Weighing fees by truck type: the truck picture tiles at the weighing and the fee of every type. While locked, every ticket pays the one standard fee.</summary>
    TruckFees
}

/// <summary>The kinds of activation key that can be sold.</summary>
public enum LicensePlan
{
    Monthly = 1,
    Annual = 2,
    Lifetime = 3
}

public enum LicenseMode
{
    /// <summary>The free trial is running: all paid features work.</summary>
    Trial,
    /// <summary>A valid activation key is installed: all paid features work.</summary>
    Licensed,
    /// <summary>Trial over (or key expired): paid features are locked.</summary>
    Locked
}

public enum LockReason
{
    None,
    /// <summary>The Agent switched the trial off (0 hours and 0 tickets).</summary>
    TrialOff,
    TrialEnded,
    LicenseExpired,
    /// <summary>The licence files were changed by hand or are unreadable.</summary>
    StateDamaged
}

/// <summary>What the screens show about the licence. Immutable snapshot, produced by <see cref="LicenseService.Refresh"/>.</summary>
/// ExpiresOn: last valid day of the installed key; null for a lifetime key (or when there is no key).
/// TrialTimeLeft: null when the trial is not limited by time (or is not running).
/// TrialTicketsLeft: null when the trial is not limited by ticket count (or is not running).
public sealed record LicenseStatus(
    LicenseMode Mode,
    LockReason Reason,
    LicensePlan? Plan,
    DateTime? ExpiresOn,
    TimeSpan? TrialTimeLeft,
    int? TrialTicketsLeft)
{
    public bool IsUnlocked => Mode != LicenseMode.Locked;
    public bool IsLifetime => Mode == LicenseMode.Licensed && Plan == LicensePlan.Lifetime;

    /// <summary>The same situation (ignores the counting-down numbers, which change all the time).</summary>
    public bool SameSituationAs(LicenseStatus other) =>
        Mode == other.Mode && Reason == other.Reason && Plan == other.Plan && ExpiresOn == other.ExpiresOn;
}

/// <summary>One thing for sale in the activation window. Titles are translation keys.</summary>
public sealed record LicenseOffer(LicensePlan Plan, string TitleKey, string DurationKey, string? Price);

/// <summary>
/// How to reach the seller. Shown in the activation window. Change them here, in one place.
/// </summary>
public static class LicenseContact
{
    public const string Email = "mailbekalu@gmail.com";
    public const string Phone = "+251 924939752";
    public const string Telegram = "t.me/bekaloo";
    public const string TelegramUrl = "https://t.me/bekaloo";

    /// <summary>The "Request a key" e-mail: the machine code is pre-filled so the seller can issue the key straight away.</summary>
    public static string MailtoUrl(string machineCode, string subject, string body) =>
        "mailto:" + Email + "?subject=" + Uri.EscapeDataString(subject) + "&body=" + Uri.EscapeDataString(body.Replace("{code}", machineCode));
}

/// <summary>
/// The activation offers. Set a price as text (for example "1,500 ETB") and it appears on the offer card; while it is null
/// the card says "Contact for price".
/// </summary>
public static class LicenseOffers
{
    public static readonly IReadOnlyList<LicenseOffer> All = new[]
    {
        new LicenseOffer(LicensePlan.Monthly,  "license.plan_monthly",  "license.plan_monthly_hint",  null),
        new LicenseOffer(LicensePlan.Annual,   "license.plan_annual",   "license.plan_annual_hint",   null),
        new LicenseOffer(LicensePlan.Lifetime, "license.plan_lifetime", "license.plan_lifetime_hint", null)
    };
}

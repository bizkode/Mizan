namespace Mizan.Core.Domain;

/// <summary>
/// The things an administrator does that are written to the activity log. The code is stored; the sentence shown comes from the
/// language file under "log." + code, so the log reads in whichever language the viewer has chosen.
/// (Codes use underscores on purpose: a dot would make the self-check treat them as language keys.)
/// </summary>
public static class ActivityActions
{
    public const string SignIn = "signin";
    public const string SignInFailed = "signin_failed";
    public const string PasswordChanged = "password_changed";
    public const string PasswordReset = "password_reset";
    public const string AgentCreated = "agent_created";

    public const string UserCreated = "user_created";
    public const string UserUpdated = "user_updated";
    public const string UserEnabled = "user_enabled";
    public const string UserDisabled = "user_disabled";

    public const string CustomerCreated = "customer_created";
    public const string CustomerUpdated = "customer_updated";
    public const string CustomerEnabled = "customer_enabled";
    public const string CustomerDisabled = "customer_disabled";
    public const string MaterialCreated = "material_created";
    public const string MaterialUpdated = "material_updated";
    public const string MaterialEnabled = "material_enabled";
    public const string MaterialDisabled = "material_disabled";
    public const string VehicleCreated = "vehicle_created";
    public const string VehicleUpdated = "vehicle_updated";
    public const string VehicleDeleted = "vehicle_deleted";
    public const string LocationCreated = "location_created";
    public const string LocationRenamed = "location_renamed";
    public const string LocationDeleted = "location_deleted";

    public const string CompanyUpdated = "company_updated";
    public const string FeeChanged = "fee_changed";

    public const string TicketEdited = "ticket_edited";
    public const string TicketVoided = "ticket_voided";

    public const string SettingsChanged = "settings_changed";
    public const string BackupMade = "backup_made";
    public const string ExportCsv = "export_csv";
    public const string ExportPdf = "export_pdf";
    public const string ReceiptsPdf = "receipts_pdf";
    public const string ReceiptsPrinted = "receipts_printed";

    /// <summary>Every action (the self-check makes sure each one has a sentence in both languages).</summary>
    public static readonly IReadOnlyList<string> All = new[]
    {
        SignIn, SignInFailed, PasswordChanged, PasswordReset, AgentCreated,
        UserCreated, UserUpdated, UserEnabled, UserDisabled,
        CustomerCreated, CustomerUpdated, CustomerEnabled, CustomerDisabled,
        MaterialCreated, MaterialUpdated, MaterialEnabled, MaterialDisabled,
        VehicleCreated, VehicleUpdated, VehicleDeleted, LocationCreated, LocationRenamed, LocationDeleted,
        CompanyUpdated, FeeChanged, TicketEdited, TicketVoided,
        SettingsChanged, BackupMade, ExportCsv, ExportPdf, ReceiptsPdf, ReceiptsPrinted
    };

    /// <summary>Language-file key of the sentence for an action.</summary>
    public static string TextKey(string action) => "log." + action;
}

/// <summary>One line of the activity log. The who-did-it columns are copies, so the line stays true when the account changes later.</summary>
public sealed class ActivityEntry
{
    public long Id { get; set; }
    public DateTime At { get; set; }
    public int? UserId { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "";
    public string Action { get; set; } = "";
    /// <summary>What it was about (a user name, a ticket number, ...), as plain text.</summary>
    public string? Subject { get; set; }
    /// <summary>Extra values for the sentence (old and new fee, the void reason, ...).</summary>
    public string[] Args { get; set; } = Array.Empty<string>();
}

/// <summary>Which log lines to show. Newest first; <see cref="BeforeId"/> continues after the last line already shown.</summary>
public sealed class ActivityFilter
{
    public DateTime? From { get; set; }         // inclusive, whole days
    public DateTime? To { get; set; }
    /// <summary>Matches the user name, full name, action code, subject or extra values.</summary>
    public string? Text { get; set; }
    public long? BeforeId { get; set; }
    public int Limit { get; set; } = 100;
    /// <summary>Also count every matching line. Turn it off when continuing after a page already shown (the total is known then).</summary>
    public bool WithTotal { get; set; } = true;
}

public sealed class ActivityPage
{
    public List<ActivityEntry> Entries { get; set; } = new();
    /// <summary>How many lines match the filter in all (not only this page); -1 when the filter asked not to count.</summary>
    public int Total { get; set; }
}

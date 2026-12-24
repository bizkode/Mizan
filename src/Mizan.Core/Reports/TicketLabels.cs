using Mizan.Core.Domain;
using Mizan.Core.Localization;

namespace Mizan.Core.Reports;

/// <summary>Turns database codes (COMPLETED, INBOUND, ...) into words in the chosen language.</summary>
public static class TicketLabels
{
    public static string Status(ITranslator tr, string? status) => status switch
    {
        TicketStatus.Open => tr.Get("status.open"),
        TicketStatus.Completed => tr.Get("status.completed"),
        TicketStatus.Voided => tr.Get("status.voided"),
        _ => status ?? ""
    };

    public static string Type(ITranslator tr, string? type) => type switch
    {
        TransactionTypes.Inbound => tr.Get("type.inbound"),
        TransactionTypes.Outbound => tr.Get("type.outbound"),
        _ => ""
    };

    public static string Role(ITranslator tr, string? role) => role switch
    {
        Roles.Agent => tr.Get("role.agent"),
        Roles.SuperAdmin => tr.Get("role.superadmin"),
        Roles.Admin => tr.Get("role.admin"),
        Roles.Operator => tr.Get("role.operator"),
        _ => role ?? ""
    };

    /// <summary>"Scale" or "Manual" for one weight.</summary>
    public static string Source(ITranslator tr, bool manual) => tr.Get(manual ? "source.manual" : "source.scale");
}

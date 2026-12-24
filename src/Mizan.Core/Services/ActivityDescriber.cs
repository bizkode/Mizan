using System.Globalization;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Reports;

namespace Mizan.Core.Services;

/// <summary>Turns a stored log line into a sentence in the chosen language ("Changed the Isuzu fee from 100.00 to 120.00 ETB").</summary>
public static class ActivityDescriber
{
    public static string Describe(ActivityEntry e, ITranslator tr)
    {
        string[] a = e.Args;
        string subject = e.Subject ?? "";
        string Arg(int i) => i < a.Length ? a[i] : "";

        switch (e.Action)
        {
            case ActivityActions.UserCreated:
            case ActivityActions.UserUpdated:
            case ActivityActions.AgentCreated:
                return tr.Format(ActivityActions.TextKey(e.Action), subject, TicketLabels.Role(tr, Arg(0)));
            case ActivityActions.FeeChanged:
                return tr.Format(ActivityActions.TextKey(e.Action), tr.Get(TruckTypes.NameKey(subject)), Money(Arg(0)), Money(Arg(1)));
            case ActivityActions.CompanyUpdated:
            case ActivityActions.SettingsChanged:
                return tr.Format(ActivityActions.TextKey(e.Action), string.Join(", ", a.Select(x => FieldName(tr, x))));
            case ActivityActions.TicketVoided:
                return tr.Format(ActivityActions.TextKey(e.Action), subject, Arg(0));
            case ActivityActions.ExportCsv:
            case ActivityActions.ExportPdf:
            case ActivityActions.ReceiptsPdf:
            case ActivityActions.ReceiptsPrinted:
                return tr.Format(ActivityActions.TextKey(e.Action), Arg(0));
            default:
                return tr.Format(ActivityActions.TextKey(e.Action), subject);
        }
    }

    /// <summary>The words for a field code written by the services ("name" -> "Company name").</summary>
    static string FieldName(ITranslator tr, string code) => code switch
    {
        FieldCodes.CompanyName => tr.Get("master.company_name"),
        FieldCodes.CompanyLogo => tr.Get("master.company_logo"),
        FieldCodes.CompanyLocation => tr.Get("master.company_location"),
        FieldCodes.CompanyPhones => tr.Get("master.company_phones"),
        FieldCodes.FirstTicket => tr.Get("master.first_ticket"),
        FieldCodes.SerialPort => tr.Get("log.field_serial"),
        FieldCodes.Printing => tr.Get("log.field_printing"),
        FieldCodes.Monitor => tr.Get("log.field_monitor"),
        _ => code
    };

    static string Money(string text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal v) ? Common.TextUtil.Money(v) : text;
}

/// <summary>Short codes for "which settings changed", stored in the log and worded by <see cref="ActivityDescriber"/>.</summary>
public static class FieldCodes
{
    public const string CompanyName = "company_name";
    public const string CompanyLogo = "company_logo";
    public const string CompanyLocation = "company_location";
    public const string CompanyPhones = "company_phones";
    public const string FirstTicket = "first_ticket";
    public const string SerialPort = "serial_port";
    public const string Printing = "printing";
    public const string Monitor = "monitor";
}

using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;

namespace Mizan.Core.Receipts;

/// <summary>
/// The slip as plain data: the same model feeds the printer, the PDF copy and the tests.
/// (No barcode and no weighing fee on the slip - by design.)
/// </summary>
public sealed class ReceiptModel
{
    public string CompanyName { get; set; } = "";
    public string Location { get; set; } = "";
    public string TelLine { get; set; } = "";

    /// <summary>TICKET NR / ENTER DATE-TIME / EXIT DATE-TIME</summary>
    public List<KeyValuePair<string, string>> Meta { get; } = new();
    /// <summary>LICENSE PLATE ... OPERATOR</summary>
    public List<KeyValuePair<string, string>> Fields { get; } = new();

    public string Weighing1 { get; set; } = "";
    public string Weighing2 { get; set; } = "";
    public string Net { get; set; } = "";

    public string DealerCaption { get; set; } = "";
    public string DriverCaption { get; set; } = "";

    /// <summary>Credit line printed at the bottom of every slip.</summary>
    public string DevelopedBy { get; set; } = ReceiptFooter.DevelopedBy;
    public string TelegramLink { get; set; } = ReceiptFooter.TelegramLink;
}

public static class ReceiptFooter
{
    public const string DevelopedBy = "Developed by Papi: +251924939752";
    public const string TelegramLink = "t.me/bekaloo";
}

public static class ReceiptFormatter
{
    public static ReceiptModel Build(WeighingTicket t, CompanySettings cs, ITranslator tr)
    {
        var m = new ReceiptModel
        {
            CompanyName = cs.CompanyName,
            Location = cs.Location,
            TelLine = tr.Get("receipt.tel") + " " + cs.PhoneNumbers,
            DealerCaption = tr.Get("receipt.dealer_copy"),
            DriverCaption = tr.Get("receipt.driver_copy")
        };

        Add(m.Meta, tr.Get("receipt.ticket_nr"), t.TicketNr.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Add(m.Meta, tr.Get("receipt.enter"), TimeFormat.DateTime(t.EnterDateTime));
        Add(m.Meta, tr.Get("receipt.exit"), TimeFormat.DateTime(t.ExitDateTime));

        // snapshot columns only: editing a customer / material in master data never changes an old slip
        Add(m.Fields, tr.Get("receipt.plate"), t.LicensePlateSnapshot);
        if (!string.IsNullOrEmpty(t.TrailerPlateSnapshot)) Add(m.Fields, tr.Get("receipt.trailer"), t.TrailerPlateSnapshot);
        Add(m.Fields, tr.Get("receipt.customer"), t.CustomerNameSnapshot);
        Add(m.Fields, tr.Get("receipt.material"), t.MaterialNameSnapshot);
        Add(m.Fields, tr.Get("receipt.from"), t.ComeFromText);
        Add(m.Fields, tr.Get("receipt.to"), t.GoFromText);
        Add(m.Fields, tr.Get("receipt.explanation"), t.Explanation);
        // the operator who took the 2nd weighing (the one who completed the ticket)
        Add(m.Fields, tr.Get("receipt.operator"), t.SecondOperatorName ?? t.OperatorName);

        m.Weighing1 = "1. " + tr.Get("receipt.weighing") + " : " + TextUtil.Kg(t.FirstWeightKg) + " kg";
        m.Weighing2 = "2. " + tr.Get("receipt.weighing") + " : " + TextUtil.Kg(t.SecondWeightKg) + " kg";
        m.Net = tr.Get("receipt.net") + " : " + TextUtil.Kg(t.NetWeightKg) + " kg";
        return m;
    }

    static void Add(List<KeyValuePair<string, string>> list, string label, string? value) =>
        list.Add(new KeyValuePair<string, string>(label, value ?? ""));
}

using System.Globalization;
using System.Text;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;

namespace Mizan.Core.Reports;

/// <summary>
/// Writes tickets as CSV: UTF-8 with BOM and CRLF so Excel opens it directly (Amharic names included).
/// Text cells that start with = + - @ are prefixed with ' so a customer name can never run as a spreadsheet formula.
/// The caller decides WHICH tickets are written (everything, or only the current search results).
/// </summary>
public static class TicketCsvExporter
{
    static readonly string[] HeaderKeys =
    {
        "col.ticket_nr", "col.status", "col.type", "col.plate", "col.trailer", "col.truck", "col.customer", "col.material",
        "col.from", "col.to", "col.enter", "col.exit", "col.weight1", "col.source1", "col.weight2", "col.source2",
        "col.net", "col.fee", "col.operator", "col.explanation"
    };

    /// <summary>Extra columns of the detailed version (Super-Admin and Agent): who took each weighing, and the scale's alibi numbers.</summary>
    static readonly string[] DetailKeys = { "col.operator1", "col.operator2", "col.alibi1", "col.alibi2" };

    /// <param name="detailed">Adds the operator of the 1st and of the 2nd weighing and both alibi numbers.</param>
    public static void Write(string path, IEnumerable<WeighingTicket> tickets, ITranslator tr, bool detailed = false)
    {
        using var w = new StreamWriter(path, false, new UTF8Encoding(true));
        Write(w, tickets, tr, detailed);
    }

    public static void Write(TextWriter w, IEnumerable<WeighingTicket> tickets, ITranslator tr, bool detailed = false)
    {
        IEnumerable<string> headers = detailed ? HeaderKeys.Concat(DetailKeys) : HeaderKeys;
        w.Write(string.Join(",", headers.Select(k => Cell(tr.Get(k)))) + "\r\n");
        foreach (WeighingTicket t in tickets)
        {
            decimal fee = t.Status == TicketStatus.Completed ? t.WeighingFeeEtb : 0m;
            bool done = t.SecondWeightKg.HasValue;
            var cells = new[]
            {
                t.TicketNr.ToString(CultureInfo.InvariantCulture),
                Cell(TicketLabels.Status(tr, t.Status)),
                Cell(TicketLabels.Type(tr, t.TransactionType)),
                Cell(t.LicensePlateSnapshot),
                Cell(t.TrailerPlateSnapshot),
                Cell(t.TruckType == null ? null : tr.Get(TruckTypes.NameKey(t.TruckType))),
                Cell(t.CustomerNameSnapshot),
                Cell(t.MaterialNameSnapshot),
                Cell(t.ComeFromText),
                Cell(t.GoFromText),
                Cell(TimeFormat.DateTime(t.EnterDateTime)),
                Cell(TimeFormat.DateTime(t.ExitDateTime)),
                TextUtil.Kg(t.FirstWeightKg),
                Cell(TicketLabels.Source(tr, t.FirstIsManual)),
                TextUtil.Kg(t.SecondWeightKg),
                done ? Cell(TicketLabels.Source(tr, t.SecondIsManual)) : "",
                TextUtil.Kg(t.NetWeightKg),
                TextUtil.MoneyRaw(fee),
                Cell(t.OperatorName),
                Cell(t.Explanation)
            };
            if (detailed)
                cells = cells.Concat(new[]
                {
                    Cell(t.FirstOperatorName ?? t.OperatorName),
                    Cell(t.SecondOperatorName),
                    t.FirstAlibiNr?.ToString(CultureInfo.InvariantCulture) ?? "",
                    t.SecondAlibiNr?.ToString(CultureInfo.InvariantCulture) ?? ""
                }).ToArray();
            w.Write(string.Join(",", cells) + "\r\n");
        }
    }

    /// <summary>RFC-4180 quoting plus the spreadsheet-formula guard, for one text cell.</summary>
    public static string Cell(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        char c0 = s[0];
        if (c0 == '=' || c0 == '+' || c0 == '-' || c0 == '@' || c0 == '\t' || c0 == '\r') s = "'" + s;
        if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0) s = "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }
}

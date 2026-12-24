using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Pdf;
using Mizan.Core.Receipts;
using Mizan.Core.Reports;

namespace Mizan.SelfCheck;

/// <summary>Writes sample PDFs so the layout can be looked at (used while developing; the checks themselves are in Checks*.cs).</summary>
static class RenderSamples
{
    public static void Run(string outDir, string assetsDir)
    {
        Directory.CreateDirectory(outDir);
        var fonts = PdfFontSet.FromDirectory(Path.Combine(assetsDir, "Fonts"));
        byte[] logo = File.ReadAllBytes(Path.Combine(assetsDir, "mizan_logo.jpg"));

        var company = new CompanySettings { CompanyName = "RIFT VALLEY MILLS", Location = "ADAMA ETHIOPIA", PhoneNumbers = "0911232549 / 0911253037" };
        var ticket = Sample(1048, "AA 12345", "Habesha Breweries", "Wheat", false);
        var amharic = Sample(1049, "ET 5-67890", "አልፋ የምግብ ኮምፕሌክስ ደንበኛ በጣም ረጅም ስም ያለው", "ስንዴ", true);

        foreach (var (lang, tr) in new[] { ("en", Localizer.English), ("am", Localizer.Amharic) })
        {
            var t = lang == "en" ? ticket : amharic;
            var model = ReceiptFormatter.Build(t, company, tr);
            File.WriteAllBytes(Path.Combine(outDir, $"receipt_a4_{lang}.pdf"), ReceiptPdf.Build(model, false, fonts, logo));
            File.WriteAllBytes(Path.Combine(outDir, $"receipt_80mm_{lang}.pdf"), ReceiptPdf.Build(model, true, fonts, logo));
        }

        var list = new List<WeighingTicket>();
        var rnd = new Random(7);
        string[] customers = { "Habesha Breweries", "አልፋ ደንበኛ", "Dashen Foods PLC", "Ethio Mills", "Meta Agro Trading" };
        string[] materials = { "Wheat", "ስንዴ", "Maize", "Sugar", "Bran" };
        for (int i = 0; i < 70; i++)
        {
            var t = Sample(1000 + i, "AA " + (10000 + i), customers[i % customers.Length], materials[i % materials.Length], i % 9 == 0);
            if (i % 11 == 0) { t.Status = TicketStatus.Voided; }
            if (i % 13 == 0) { t.Status = TicketStatus.Open; t.SecondWeightKg = null; t.NetWeightKg = null; t.ExitDateTime = null; t.TransactionType = null; }
            t.FirstWeightKg = 12000 + rnd.Next(0, 30000);
            list.Add(t);
        }
        var summary = new TicketSummary
        {
            TicketCount = list.Count,
            CompletedCount = list.Count(x => x.Status == TicketStatus.Completed),
            VoidedCount = list.Count(x => x.Status == TicketStatus.Voided),
            TotalNetKg = list.Where(x => x.Status == TicketStatus.Completed).Sum(x => x.NetWeightKg ?? 0),
            InboundNetKg = 250000, OutboundNetKg = 410500, TotalFeeEtb = 12500m
        };
        foreach (var (lang, tr) in new[] { ("en", Localizer.English), ("am", Localizer.Amharic) })
        {
            var info = new ReportInfo { CompanyName = "RIFT VALLEY MILLS", ScopeText = tr.Get("report.scope_search"), GeneratedAt = new EthiopiaNow().Value };
            info.Criteria.Add(tr.Format("report.criteria.customer", "Habesha"));
            File.WriteAllBytes(Path.Combine(outDir, $"report_{lang}.pdf"), TicketReportPdf.Build(list, summary, info, tr, fonts, logo));

            // the detailed report (Super-Admin / Agent): both operators and alibi numbers under each ticket
            var detailedInfo = new ReportInfo { CompanyName = "RIFT VALLEY MILLS", ScopeText = tr.Get("report.scope_search"), GeneratedAt = new EthiopiaNow().Value, Detailed = true };
            File.WriteAllBytes(Path.Combine(outDir, $"report_detailed_{lang}.pdf"), TicketReportPdf.Build(list, summary, detailedInfo, tr, fonts, logo));
        }

        // receipts in bulk: one copy each, two per A4 page with a wide gap to tear along (and one per 80 mm page)
        var batch = new List<ReceiptModel>();
        for (int i = 0; i < 5; i++)
        {
            var t = Sample(2000 + i, "AA " + (30000 + i), customers[i % customers.Length], materials[i % materials.Length], false);
            t.FirstOperatorName = "Abel First"; t.SecondOperatorName = "Sara Second";
            batch.Add(ReceiptFormatter.Build(t, company, Localizer.English));
        }
        File.WriteAllBytes(Path.Combine(outDir, "receipts_batch_a4.pdf"), ReceiptPdf.BuildBatch(batch, false, fonts, logo));
        File.WriteAllBytes(Path.Combine(outDir, "receipts_batch_80mm.pdf"), ReceiptPdf.BuildBatch(batch, true, fonts, logo));
    }

    sealed class EthiopiaNow { public DateTime Value => new Mizan.Core.Common.EthiopiaClock().Now; }

    static WeighingTicket Sample(int nr, string plate, string customer, string material, bool manual) => new()
    {
        Id = nr, TicketNr = nr, LicensePlateSnapshot = plate, TrailerPlateSnapshot = "BB 998",
        CustomerNameSnapshot = customer, MaterialNameSnapshot = material,
        ComeFromText = "Adama", GoFromText = "Addis Ababa", Explanation = "Delivery note 8841/26",
        FirstWeightKg = 38250, SecondWeightKg = 14120, NetWeightKg = 24130, FirstIsManual = manual, SecondIsManual = manual,
        EnterDateTime = new DateTime(2026, 11, 30, 21, 5, 0), ExitDateTime = new DateTime(2026, 11, 30, 21, 31, 0),
        Status = TicketStatus.Completed, TransactionType = TransactionTypes.Inbound, OperatorName = manual ? "Abebe Kebede" : "Sara Tesfaye"
    };
}

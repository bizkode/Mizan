using System.Globalization;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Pdf;

namespace Mizan.Core.Reports;

/// <summary>What the report says about itself (header lines).</summary>
public sealed class ReportInfo
{
    public string CompanyName { get; set; } = "";
    /// <summary>"All tickets" or "Search results only" - which tickets are in the report.</summary>
    public string ScopeText { get; set; } = "";
    /// <summary>Human-readable search criteria, one per line ("Customer: ...", "From: ...").</summary>
    public List<string> Criteria { get; } = new();
    public DateTime GeneratedAt { get; set; }
    /// <summary>The very detailed version (Super-Admin and Agent): a second line under every ticket with both weighings, who took them and the alibi numbers.</summary>
    public bool Detailed { get; set; }
}

/// <summary>
/// A4 landscape ticket report: header with logo on every page, KPI cards, material breakdown, ticket table with a repeating
/// header row, and "page x of y" footers. Drawn with the built-in PDF writer, so Amharic text is embedded and always prints.
/// </summary>
public static class TicketReportPdf
{
    const double PageW = 841.89, PageH = 595.28, Margin = 28;
    const uint Navy = 0x1D3A6B, Crimson = 0xB81D24, Green = 0x0B6B3A, Gold = 0xF5B014, Ink = 0x262E38, Gray = 0x6E7886,
               Border = 0xD6DBE2, RowAlt = 0xF6F8FC, White = 0xFFFFFF, TintGreen = 0xEDF7F1, TintGold = 0xFEF9E8, TintRed = 0xFCEEEE;

    sealed record Col(string HeaderKey, double Width, bool Right);

    static readonly Col[] Cols =
    {
        new("col.ticket_nr_short", 38, true), new("col.date", 92, false), new("col.plate", 64, false),
        new("col.customer", 96, false), new("col.material", 74, false), new("col.weight1_short", 48, true),
        new("col.weight2_short", 48, true), new("col.net", 56, true), new("col.type", 46, false),
        new("col.status", 54, false), new("col.mode", 40, false), new("col.truck", 58, false),
        new("col.operator", 0, false)   // 0 = takes the rest
    };

    public static byte[] Build(IReadOnlyList<WeighingTicket> tickets, TicketSummary summary, ReportInfo info,
                               ITranslator tr, PdfFontSet fonts, byte[]? logoJpeg)
    {
        var doc = new PdfDocumentBuilder(fonts);
        int? logoId = null; (int W, int H) logoSize = (0, 0);
        if (logoJpeg != null) { logoId = doc.AddJpeg(logoJpeg); logoSize = doc.ImageSize(logoId.Value); }

        var pages = new List<PdfPageBuilder>();
        PdfPageBuilder page = null!;
        double y = 0;
        double contentW = PageW - Margin * 2;

        // fixed column x positions (last column takes what is left)
        double fixedW = Cols.Take(Cols.Length - 1).Sum(c => c.Width);
        double[] widths = Cols.Select(c => c.Width > 0 ? c.Width : contentW - fixedW).ToArray();
        double[] xs = new double[Cols.Length];
        double colX = Margin;
        for (int i = 0; i < Cols.Length; i++) { xs[i] = colX; colX += widths[i]; }

        void NewPage()
        {
            page = doc.AddPage(PageW, PageH);
            pages.Add(page);
            y = DrawPageHeader(page, info, tr, logoId, logoSize);
        }

        double rowH = 17;

        void EnsureSpace(double h, Action? repeatHeader = null)
        {
            if (y + h <= PageH - Margin - 18) return;
            NewPage();
            repeatHeader?.Invoke();
        }

        void TableHeader()
        {
            page.FillRect(Margin, y, contentW, rowH + 2, Navy);
            for (int i = 0; i < Cols.Length; i++)
            {
                string title = Fit(page, tr.Get(Cols[i].HeaderKey), 7.8, true, widths[i] - 6);
                if (Cols[i].Right) page.TextRight(title, xs[i] + widths[i] - 3, y + 4, 7.8, true, White);
                else page.Text(title, xs[i] + 3, y + 4, 7.8, true, White);
            }
            y += rowH + 2;
        }

        NewPage();

        // ---- criteria
        if (!string.IsNullOrEmpty(info.ScopeText))
        {
            page.Text(info.ScopeText, Margin, y, 9.5, true, Green);
            y += PdfPageBuilder.LineHeight(9.5);
        }
        foreach (string line in info.Criteria)
        {
            page.Text(Fit(page, line, 8.5, false, contentW), Margin, y, 8.5, false, Gray);
            y += PdfPageBuilder.LineHeight(8.5);
        }
        y += 6;

        // ---- KPI cards
        var cards = new (string Label, string Value, uint Tint, uint Accent)[]
        {
            (tr.Get("kpi.tickets"), summary.TicketCount.ToString(CultureInfo.InvariantCulture), White, Ink),
            (tr.Get("kpi.completed"), summary.CompletedCount.ToString(CultureInfo.InvariantCulture), TintGreen, Green),
            (tr.Get("kpi.voided"), summary.VoidedCount.ToString(CultureInfo.InvariantCulture), TintRed, Crimson),
            (tr.Get("kpi.open"), summary.OpenCount.ToString(CultureInfo.InvariantCulture), TintGold, 0x9A6B00),
            (tr.Get("kpi.net_total"), TextUtil.Kg(summary.TotalNetKg) + " kg", TintGreen, Green),
            (tr.Get("kpi.inbound"), TextUtil.Kg(summary.InboundNetKg) + " kg", White, Ink),
            (tr.Get("kpi.outbound"), TextUtil.Kg(summary.OutboundNetKg) + " kg", White, Ink),
            (tr.Get("kpi.fees"), TextUtil.Money(summary.TotalFeeEtb), TintGold, 0x9A6B00)
        };
        double gap = 7, cardW = (contentW - gap * (cards.Length - 1)) / cards.Length, cardH = 44;
        for (int i = 0; i < cards.Length; i++)
        {
            double cx = Margin + i * (cardW + gap);
            page.FillRect(cx, y, cardW, cardH, cards[i].Tint);
            page.StrokeRect(cx, y, cardW, cardH, 0.7, Border);
            page.FillRect(cx, y, 3, cardH, cards[i].Accent);
            page.Text(Fit(page, cards[i].Label, 7.5, false, cardW - 14), cx + 9, y + 6, 7.5, false, Gray);
            page.Text(Fit(page, cards[i].Value, 12.5, true, cardW - 14), cx + 9, y + 21, 12.5, true, cards[i].Accent);
        }
        y += cardH + 12;

        // ---- material breakdown (completed tickets only)
        var byMaterial = tickets.Where(t => t.Status == TicketStatus.Completed)
            .GroupBy(t => string.IsNullOrWhiteSpace(t.MaterialNameSnapshot) ? "-" : t.MaterialNameSnapshot!)
            .Select(g => (Name: g.Key, Count: g.Count(), Net: g.Sum(t => t.NetWeightKg ?? 0)))
            .OrderByDescending(g => g.Net).ToList();

        if (byMaterial.Count > 0)
        {
            const int Max = 6;
            var shown = byMaterial.Take(Max).ToList();
            if (byMaterial.Count > Max)
                shown.Add((tr.Get("report.others"), byMaterial.Skip(Max).Sum(g => g.Count), byMaterial.Skip(Max).Sum(g => g.Net)));

            EnsureSpace(24 + shown.Count * 14);
            page.Text(tr.Get("report.materials"), Margin, y, 10, true, Ink);
            y += PdfPageBuilder.LineHeight(10) + 2;
            double mw = Math.Min(420, contentW);
            double maxNet = shown.Max(s => s.Net);
            foreach (var m in shown)
            {
                page.Text(Fit(page, m.Name, 8.5, false, 150), Margin, y, 8.5, false, Ink);
                double barX = Margin + 160, barMax = mw - 160 - 130;
                double bw = maxNet > 0 ? Math.Max(1.5, barMax * m.Net / maxNet) : 1.5;
                page.FillRect(barX, y + 2, bw, 8, Green);
                page.TextRight(TextUtil.Kg(m.Net) + " kg", Margin + mw - 50, y, 8.5, true, Ink);
                page.TextRight(m.Count.ToString(CultureInfo.InvariantCulture) + " " + tr.Get("report.tickets_short"), Margin + mw, y, 8, false, Gray);
                y += 14;
            }
            y += 8;
        }

        // ---- ticket table
        EnsureSpace(rowH * 3 + 20);
        page.Text(tr.Get("report.tickets"), Margin, y, 10, true, Ink);
        y += PdfPageBuilder.LineHeight(10) + 3;
        TableHeader();

        int row = 0;
        double detailH = info.Detailed ? 11 : 0;   // the second line of the detailed version
        foreach (WeighingTicket t in tickets)
        {
            EnsureSpace(rowH + detailH, TableHeader);
            bool voided = t.Status == TicketStatus.Voided;
            uint ink = voided ? 0x9AA3AF : Ink;
            if (row % 2 == 1) page.FillRect(Margin, y, contentW, rowH + detailH, RowAlt);

            string[] cells =
            {
                t.TicketNr.ToString(CultureInfo.InvariantCulture),
                TimeFormat.DateTime(t.ExitDateTime ?? t.EnterDateTime),
                t.LicensePlateSnapshot,
                t.CustomerNameSnapshot ?? "",
                t.MaterialNameSnapshot ?? "",
                TextUtil.Kg(t.FirstWeightKg),
                TextUtil.Kg(t.SecondWeightKg),
                voided ? "-" : TextUtil.Kg(t.NetWeightKg),
                TicketLabels.Type(tr, t.TransactionType),
                TicketLabels.Status(tr, t.Status),
                t.IsManual ? tr.Get("source.manual") : tr.Get("source.scale"),
                t.TruckType == null ? "" : tr.Get(TruckTypes.ShortKey(t.TruckType)),
                t.OperatorName ?? ""
            };
            for (int i = 0; i < cells.Length; i++)
            {
                string text = Fit(page, cells[i], 8, i == 7, widths[i] - 6);
                uint color = ink;
                if (i == 9 && !voided) color = t.Status == TicketStatus.Completed ? Green : 0x9A6B00;
                if (i == 9 && voided) color = Crimson;
                if (Cols[i].Right) page.TextRight(text, xs[i] + widths[i] - 3, y + 4, 8, i == 7, color);
                else page.Text(text, xs[i] + 3, y + 4, 8, i == 7, color);
            }
            if (info.Detailed)
            {
                double half = contentW / 2 - 6;
                page.Text(Fit(page, DetailText(t, first: true, tr), 7.2, false, half), xs[0] + 3, y + rowH - 3, 7.2, false, Gray);
                page.Text(Fit(page, DetailText(t, first: false, tr), 7.2, false, half), Margin + contentW / 2, y + rowH - 3, 7.2, false, Gray);
            }
            page.Line(Margin, y + rowH + detailH, Margin + contentW, y + rowH + detailH, 0.3, Border);
            y += rowH + detailH;
            row++;
        }

        if (tickets.Count == 0)
        {
            page.Text(tr.Get("report.no_tickets"), Margin + 4, y + 6, 9, false, Gray);
            y += rowH + 8;
        }
        else
        {
            EnsureSpace(rowH + 4, TableHeader);
            page.FillRect(Margin, y, contentW, rowH + 1, TintGreen);
            page.Text(tr.Get("report.total_completed"), xs[0] + 3, y + 4, 8.5, true, Green);
            page.TextRight(TextUtil.Kg(summary.TotalNetKg) + " kg", xs[7] + widths[7] - 3, y + 4, 8.5, true, Green);
            y += rowH + 1;
        }

        // ---- footers (known page count only now)
        for (int i = 0; i < pages.Count; i++)
        {
            var p = pages[i];
            p.Line(Margin, PageH - Margin - 6, PageW - Margin, PageH - Margin - 6, 0.5, Border);
            p.Text(tr.Get("report.generated") + " " + TimeFormat.DateTime(info.GeneratedAt), Margin, PageH - Margin - 2, 7.5, false, Gray);
            p.TextRight(tr.Format("report.page_of", i + 1, pages.Count), PageW - Margin, PageH - Margin - 2, 7.5, false, Gray);
        }
        return doc.Save();
    }

    /// <summary>"1st: 38,250 kg | 30/11/2026 09:05 PM | Abel Kebede | Scale | #1234" (or the 2nd weighing).</summary>
    static string DetailText(WeighingTicket t, bool first, ITranslator tr)
    {
        var parts = new List<string>();
        if (first)
        {
            parts.Add(TextUtil.Kg(t.FirstWeightKg) + " kg");
            parts.Add(TimeFormat.DateTime(t.EnterDateTime));
            parts.Add(t.FirstOperatorName ?? t.OperatorName ?? "-");
            parts.Add(TicketLabels.Source(tr, t.FirstIsManual));
            if (t.FirstAlibiNr.HasValue) parts.Add("#" + t.FirstAlibiNr.Value.ToString(CultureInfo.InvariantCulture));
        }
        else if (t.SecondWeightKg.HasValue)
        {
            parts.Add(TextUtil.Kg(t.SecondWeightKg) + " kg");
            parts.Add(TimeFormat.DateTime(t.ExitDateTime));
            parts.Add(t.SecondOperatorName ?? "-");
            parts.Add(TicketLabels.Source(tr, t.SecondIsManual));
            if (t.SecondAlibiNr.HasValue) parts.Add("#" + t.SecondAlibiNr.Value.ToString(CultureInfo.InvariantCulture));
        }
        else parts.Add("-");
        return tr.Get(first ? "report.detail_first" : "report.detail_second") + ": " + string.Join(" | ", parts);
    }

    static double DrawPageHeader(PdfPageBuilder page, ReportInfo info, ITranslator tr, int? logoId, (int W, int H) logo)
    {
        double y = Margin;
        double x = Margin;
        if (logoId.HasValue && logo.W > 0)
        {
            double h = 30, w = h * logo.W / logo.H;
            page.Image(logoId.Value, x, y, w, h);
            x += w + 10;
        }
        page.Text(info.CompanyName, x, y + 2, 14, true, Navy);
        page.Text(tr.Get("report.title"), x, y + 20, 9, false, Gray);
        page.TextRight(tr.Get("report.title"), PageW - Margin, y + 2, 14, true, Green);
        page.TextRight(TimeFormat.DateTime(info.GeneratedAt), PageW - Margin, y + 20, 9, false, Gray);
        y += 38;
        page.FillRect(Margin, y, PageW - Margin * 2, 2, Navy);
        page.FillRect(Margin, y + 2, 60, 2, Gold);
        return y + 12;
    }

    /// <summary>Shortens text with "..." so it fits the width (measured with the real font, Amharic included).</summary>
    static string Fit(PdfPageBuilder page, string text, double size, bool bold, double maxWidth)
    {
        if (string.IsNullOrEmpty(text)) return "";
        if (page.MeasureText(text, size, bold) <= maxWidth) return text;
        int n = text.Length;
        while (n > 1 && page.MeasureText(text.Substring(0, n) + "...", size, bold) > maxWidth) n--;
        return text.Substring(0, n) + "...";
    }
}

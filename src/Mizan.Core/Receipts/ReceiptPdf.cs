using Mizan.Core.Pdf;

namespace Mizan.Core.Receipts;

/// <summary>Draws the shared slip layout onto a PDF page - used for "save receipt as PDF" and for checking the layout.</summary>
public sealed class PdfReceiptCanvas : IReceiptCanvas
{
    readonly PdfPageBuilder page;
    readonly int? logoId;
    public PdfReceiptCanvas(PdfPageBuilder page, int? logoId) { this.page = page; this.logoId = logoId; }

    public double MeasureText(string text, double size, bool bold) => page.MeasureText(text, size, bold);
    public double LineHeight(double size) => PdfPageBuilder.LineHeight(size);
    public void DrawText(string text, double x, double y, double size, bool bold) => page.Text(text, x, y, size, bold, 0x000000);
    public void DrawLine(double x1, double y1, double x2, double y2, double thickness, bool dashed) => page.Line(x1, y1, x2, y2, thickness, 0x000000, dashed);
    public void DrawLogo(double x, double y, double w, double h) { if (logoId.HasValue) page.Image(logoId.Value, x, y, w, h); }
    public void FillCircle(double cx, double cy, double r, uint rgb) => page.FillCircle(cx, cy, r, rgb);
    public void FillPolygon(IReadOnlyList<(double X, double Y)> points, uint rgb) => page.FillPolygon(points, rgb);
}

public static class ReceiptPdf
{
    public const double A4Width = 595.28, A4Height = 841.89;
    public const double ThermalWidth = 226.8;   // 80 mm paper

    // 80 mm roll margin - the Windows printer uses the very same number, so a printed receipt looks like the PDF.
    public const double ThermalMargin = 8;

    /// <summary>
    /// One receipt, two copies. A4: dealer copy on top and driver copy below on one page, with a wide tear gap between them.
    /// 80 mm: one slip per page (dealer copy, then driver copy), page height fitted to the slip.
    /// </summary>
    public static byte[] Build(ReceiptModel model, bool thermal, PdfFontSet fonts, byte[]? logoJpeg) =>
        BuildSlips(new[] { (model, model.DealerCaption), (model, model.DriverCaption) }, thermal, fonts, logoJpeg);

    /// <summary>
    /// Several receipts in one PDF, each printed ONCE and without any "dealer / driver" caption.
    /// A4 portrait: two receipts per page with the tear gap between them. 80 mm: one receipt per page.
    /// </summary>
    public static byte[] BuildBatch(IReadOnlyList<ReceiptModel> models, bool thermal, PdfFontSet fonts, byte[]? logoJpeg) =>
        BuildSlips(models.Select(m => (m, "")).ToList(), thermal, fonts, logoJpeg);

    static byte[] BuildSlips(IReadOnlyList<(ReceiptModel Model, string Caption)> slips, bool thermal, PdfFontSet fonts, byte[]? logoJpeg)
    {
        var doc = new PdfDocumentBuilder(fonts);
        int? logoId = null;
        LogoInfo? logo = null;
        if (logoJpeg != null)
        {
            logoId = doc.AddJpeg(logoJpeg);
            var (lw, lh) = doc.ImageSize(logoId.Value);
            logo = new LogoInfo(lw, lh);
        }

        if (thermal)
        {
            const double margin = ThermalMargin;
            double w = ThermalWidth - margin * 2;
            foreach (var (model, caption) in slips)
            {
                // measure on a scratch page first so the page is exactly as tall as the slip
                var scratch = new PdfDocumentBuilder(fonts).AddPage(ThermalWidth, 2000);
                double h = ReceiptSlipLayout.Measure(new PdfReceiptCanvas(scratch, null), model, caption, true, w, logo, 1.0);
                var page = doc.AddPage(ThermalWidth, h + margin * 2);
                ReceiptSlipLayout.Draw(new PdfReceiptCanvas(page, logoId), model, caption, true, margin, margin, w, logo, 1.0);
            }
        }
        else
        {
            foreach (var sheet in ReceiptSheetLayout.Sheets(slips))
            {
                var page = doc.AddPage(A4Width, A4Height);
                ReceiptSheetLayout.Draw(new PdfReceiptCanvas(page, logoId), A4Width, A4Height, sheet, logo);
            }
        }
        return doc.Save();
    }
}

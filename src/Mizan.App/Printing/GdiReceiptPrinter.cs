using System.Drawing;
using System.Drawing.Printing;
using Mizan.Core.Receipts;
using Mizan.Core.Settings;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.App.Printing;

/// <summary>
/// Prints receipts on a normal Windows printer.
///   A4 page:       two slips per page with a wide tear gap and a dashed cut line between them.
///   80 mm roll:    one slip per page.
/// A single receipt prints as dealer copy + driver copy; a batch prints every receipt once, without captions.
/// The drawing itself is <see cref="ReceiptSheetLayout"/> / <see cref="ReceiptSlipLayout"/> (shared with the PDF);
/// this class only talks to the printer.
/// </summary>
public sealed class GdiReceiptPrinter : IReceiptPrinter
{
    const double PointsPerHundredthInch = 72.0 / 100.0;
    readonly IPdfAssets assets;

    public GdiReceiptPrinter(IPdfAssets assets) { this.assets = assets; }

    public IReadOnlyList<string> GetPrinterNames()
    {
        var names = new List<string>();
        try
        {
            foreach (string name in PrinterSettings.InstalledPrinters) names.Add(name);
        }
        catch { /* no print spooler: an empty list is fine, the settings page then offers only the default printer */ }
        return names;
    }

    // printing can take a moment (spooler, network printer): never on the screen's thread
    public Task PrintAsync(ReceiptModel receipt, AppSettings settings) =>
        Task.Run(() => PrintNow(new[] { (receipt, receipt.DealerCaption), (receipt, receipt.DriverCaption) }, settings,
                                "Receipt " + receipt.Meta.FirstOrDefault().Value));

    public Task PrintBatchAsync(IReadOnlyList<ReceiptModel> receipts, AppSettings settings) =>
        Task.Run(() => PrintNow(receipts.Select(r => (r, "")).ToList(), settings, "Receipts (" + receipts.Count + ")"));

    void PrintNow(IReadOnlyList<(ReceiptModel Model, string Caption)> slips, AppSettings settings, string documentName)
    {
        if (slips.Count == 0) return;
        bool thermal = settings.PrintMode == PrintMode.Receipt80mm;

        using Image? logo = LoadLogo();
        LogoInfo? logoInfo = logo == null ? null : new LogoInfo(logo.Width, logo.Height);

        using var document = new PrintDocument { DocumentName = documentName };
        if (!string.IsNullOrWhiteSpace(settings.PrinterName)) document.PrinterSettings.PrinterName = settings.PrinterName;
        if (!document.PrinterSettings.IsValid) throw new InvalidOperationException("The printer '" + document.PrinterSettings.PrinterName + "' is not available.");
        document.PrintController = new StandardPrintController();   // no "Printing page 1 of 2" pop-up
        document.OriginAtMargins = false;
        document.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);

        int next = 0;   // the next slip (80 mm) or the next sheet's first slip (A4) to print

        if (thermal)
        {
            const double margin = ReceiptPdf.ThermalMargin;
            double width = ReceiptPdf.ThermalWidth - margin * 2;

            // the roll is as tall as the slip: tell the driver before each page
            document.QueryPageSettings += (_, e) =>
            {
                using var bitmap = new Bitmap(1, 1);
                using Graphics g = Graphics.FromImage(bitmap);
                using var canvas = new GdiReceiptCanvas(g, null);
                var (model, caption) = slips[Math.Min(next, slips.Count - 1)];
                double height = ReceiptSlipLayout.Measure(canvas, model, caption, true, width, logoInfo, 1.0) + margin * 2;
                int hundredths = (int)Math.Ceiling(height / PointsPerHundredthInch);
                try { e.PageSettings.PaperSize = new PaperSize("Receipt", 315, hundredths); } catch { /* the driver keeps its own roll size */ }
            };

            document.PrintPage += (_, e) =>
            {
                var (model, caption) = slips[next];
                using var canvas = new GdiReceiptCanvas(e.Graphics!, logo);
                ReceiptSlipLayout.Draw(canvas, model, caption, true, margin, margin, width, logoInfo, 1.0);
                next++;
                e.HasMorePages = next < slips.Count;
            };
        }
        else
        {
            document.PrintPage += (_, e) =>
            {
                double pageWidth = e.PageBounds.Width * PointsPerHundredthInch;
                double pageHeight = e.PageBounds.Height * PointsPerHundredthInch;
                var sheet = slips.Skip(next).Take(2).ToList();

                using var canvas = new GdiReceiptCanvas(e.Graphics!, logo);
                ReceiptSheetLayout.Draw(canvas, pageWidth, pageHeight, sheet, logoInfo);
                next += sheet.Count;
                e.HasMorePages = next < slips.Count;
            };
        }

        document.Print();
    }

    Image? LoadLogo()
    {
        byte[]? bytes = assets.LogoJpeg;
        if (bytes == null) return null;
        // GDI+ needs the stream to stay open while the image is used; Image.FromStream(copy) keeps its own reference
        using var stream = new MemoryStream(bytes);
        using var original = Image.FromStream(stream);
        return new Bitmap(original);
    }
}

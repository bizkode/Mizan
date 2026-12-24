using Mizan.Core.Common;
using Mizan.Core.Licensing;
using Mizan.Core.Localization;
using Mizan.Core.Receipts;
using Mizan.Core.Settings;

namespace Mizan.ViewModels.Infrastructure;

/// <summary>Print a receipt, or save it as a PDF. Shared by the Weighing and Reports screens.</summary>
public sealed class ReceiptActions
{
    readonly AppSession session;
    public ReceiptActions(AppSession session) { this.session = session; }

    ReceiptModel Build(int ticketId)
    {
        ITranslator language = Localizer.For(session.Settings.ReceiptLanguage);
        return session.Services.Weighing.GetReceipt(ticketId, language);
    }

    /// <summary>The most receipts one batch export or print can hold.</summary>
    public const int BatchLimit = 2000;

    public async Task PrintAsync(int ticketId)
    {
        ReceiptModel model = Build(ticketId);
        await session.Services.Printer.PrintAsync(model, session.Settings);
    }

    /// <summary>Asks where to save, writes the PDF and opens it. Returns the path, or null when cancelled.</summary>
    public async Task<string?> SavePdfAsync(int ticketId, int ticketNr)
    {
        session.Services.License.Require(PaidFeature.ReceiptPdf);
        var svc = session.Services;
        ReceiptModel model = Build(ticketId);
        string suggested = "receipt_" + ticketNr.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string? path = await svc.Dialogs.PickSaveFileAsync(Localizer.Instance.Get("receipt.save_pdf"), suggested, "pdf", "PDF");
        if (path == null) return null;

        bool thermal = session.Settings.PrintMode == PrintMode.Receipt80mm;
        byte[] bytes = await Task.Run(() => ReceiptPdf.Build(model, thermal, svc.Pdf.Fonts, svc.Pdf.LogoJpeg));
        await File.WriteAllBytesAsync(path, bytes);
        svc.Files.OpenFile(path);
        return path;
    }

    List<ReceiptModel> BuildMany(IReadOnlyList<int> ticketIds)
    {
        if (ticketIds.Count == 0) throw new BusinessRuleException("err.nothing_selected");
        if (ticketIds.Count > BatchLimit) throw new BusinessRuleException("err.batch_too_many", BatchLimit);
        return ticketIds.Select(Build).ToList();
    }

    /// <summary>
    /// Several receipts in one A4 portrait PDF: each receipt ONCE, no "dealer / driver" caption, two per page with a wide tear gap.
    /// Asks where to save, writes the file and opens it. Returns the path, or null when cancelled.
    /// </summary>
    public async Task<string?> SaveBatchPdfAsync(IReadOnlyList<int> ticketIds)
    {
        var svc = session.Services;
        svc.License.Require(PaidFeature.BatchReceipts);
        List<ReceiptModel> models = BuildMany(ticketIds);
        string stamp = TimeFormat.FileStamp(svc.Clock.Now);
        string? path = await svc.Dialogs.PickSaveFileAsync(Localizer.Instance.Get("receipt.save_batch_pdf"), "receipts_" + stamp, "pdf", "PDF");
        if (path == null) return null;

        // a sheet of receipts is always A4 portrait, whatever roll or paper the printer uses
        byte[] bytes = await Task.Run(() => ReceiptPdf.BuildBatch(models, thermal: false, svc.Pdf.Fonts, svc.Pdf.LogoJpeg));
        await File.WriteAllBytesAsync(path, bytes);
        svc.Files.OpenFile(path);
        return path;
    }

    /// <summary>Prints several receipts, one copy each, the way the print settings say (A4 pages or 80 mm roll). Returns how many.</summary>
    public async Task<int> PrintBatchAsync(IReadOnlyList<int> ticketIds)
    {
        var svc = session.Services;
        svc.License.Require(PaidFeature.BatchReceipts);
        List<ReceiptModel> models = BuildMany(ticketIds);
        await svc.Printer.PrintBatchAsync(models, session.Settings);
        return models.Count;
    }
}

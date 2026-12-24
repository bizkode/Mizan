namespace Mizan.Core.Receipts;

/// <summary>
/// Where the slips go on an A4 page: one slip in the upper half, one in the lower half, and a WIDE empty gap between them with
/// a dashed cut line through its middle, so the page is easy to tear into two receipts. The PDF writer and the Windows printer
/// both use this, so a printed page looks exactly like the PDF.
/// </summary>
public static class ReceiptSheetLayout
{
    public const double MarginX = 50, MarginY = 30;

    /// <summary>The empty band between the two slips (points; 64 pt is about 2.3 cm). The dashed cut line runs through its middle.</summary>
    public const double TearGap = 64;

    /// <summary>
    /// Draws one or two slips. The second slip always starts in the lower half, so the cut line is at the same height on every
    /// sheet (the middle of the page). <paramref name="caption"/> is the "dealer / driver copy" line; empty for single copies.
    /// </summary>
    public static void Draw(IReceiptCanvas canvas, double pageWidth, double pageHeight,
                            IReadOnlyList<(ReceiptModel Model, string Caption)> slips, LogoInfo? logo)
    {
        if (slips.Count == 0) return;
        double width = pageWidth - MarginX * 2;
        double slipHeight = (pageHeight - MarginY * 2 - TearGap) / 2;

        // the same scale for both slips, so the two halves of a sheet look alike
        double scale = 1.0;
        foreach (var (model, caption) in slips)
            scale = Math.Min(scale, ReceiptSlipLayout.FitScale(canvas, model, caption, false, width, logo, slipHeight));

        ReceiptSlipLayout.Draw(canvas, slips[0].Model, slips[0].Caption, false, MarginX, MarginY, width, logo, scale);
        if (slips.Count < 2) return;

        double cutY = MarginY + slipHeight + TearGap / 2;
        canvas.DrawLine(MarginX, cutY, MarginX + width, cutY, 0.8, true);
        ReceiptSlipLayout.Draw(canvas, slips[1].Model, slips[1].Caption, false, MarginX, MarginY + slipHeight + TearGap, width, logo, scale);
    }

    /// <summary>The slips of a list grouped into sheets of two.</summary>
    public static IEnumerable<IReadOnlyList<(ReceiptModel Model, string Caption)>> Sheets(IReadOnlyList<(ReceiptModel Model, string Caption)> slips)
    {
        for (int i = 0; i < slips.Count; i += 2)
            yield return slips.Skip(i).Take(2).ToList();
    }
}

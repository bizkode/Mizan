using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Mizan.Core.Receipts;

namespace Mizan.App.Printing;

/// <summary>
/// Draws the shared receipt layout (<see cref="ReceiptSlipLayout"/>) on a Windows printer page with GDI+.
/// Units are points (1/72 inch) - the same units as the PDF - so the printed slip and the PDF slip are the same drawing.
/// </summary>
public sealed class GdiReceiptCanvas : IReceiptCanvas, IDisposable
{
    const string LatinFont = "Arial";
    const string EthiopicFont = "Nirmala UI";   // Windows' own font with Amharic letters

    readonly Graphics g;
    readonly Image? logo;
    readonly StringFormat format;
    readonly Dictionary<(string Family, float Size, bool Bold), Font> fonts = new();

    public GdiReceiptCanvas(Graphics graphics, Image? logoImage)
    {
        g = graphics;
        logo = logoImage;
        g.PageUnit = GraphicsUnit.Point;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        // "typographic" = no extra padding around the text, so measuring and drawing agree to the point
        format = new StringFormat(StringFormat.GenericTypographic);
        format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
    }

    Font FontFor(string text, double size, bool bold)
    {
        string family = ContainsEthiopic(text) ? EthiopicFont : LatinFont;
        var key = (family, (float)size, bold);
        if (!fonts.TryGetValue(key, out Font? f))
        {
            f = new Font(family, (float)size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
            fonts[key] = f;
        }
        return f;
    }

    static bool ContainsEthiopic(string text)
    {
        foreach (char ch in text)
            if (ch >= 'ሀ' && ch <= '᎟') return true;
        return false;
    }

    public double MeasureText(string text, double size, bool bold) =>
        string.IsNullOrEmpty(text) ? 0 : g.MeasureString(text, FontFor(text, size, bold), PointF.Empty, format).Width;

    public double LineHeight(double size) => size * 1.25;   // same value as the PDF writer

    public void DrawText(string text, double x, double y, double size, bool bold)
    {
        if (string.IsNullOrEmpty(text)) return;
        g.DrawString(text, FontFor(text, size, bold), Brushes.Black, (float)x, (float)y, format);
    }

    public void DrawLine(double x1, double y1, double x2, double y2, double thickness, bool dashed)
    {
        using var pen = new Pen(Color.Black, (float)thickness);
        if (dashed) pen.DashStyle = DashStyle.Dash;
        g.DrawLine(pen, (float)x1, (float)y1, (float)x2, (float)y2);
    }

    public void DrawLogo(double x, double y, double w, double h)
    {
        if (logo != null) g.DrawImage(logo, (float)x, (float)y, (float)w, (float)h);
    }

    public void FillCircle(double cx, double cy, double r, uint rgb)
    {
        using var brush = new SolidBrush(Color.FromArgb(255, (int)((rgb >> 16) & 0xFF), (int)((rgb >> 8) & 0xFF), (int)(rgb & 0xFF)));
        g.FillEllipse(brush, (float)(cx - r), (float)(cy - r), (float)(2 * r), (float)(2 * r));
    }

    public void FillPolygon(IReadOnlyList<(double X, double Y)> points, uint rgb)
    {
        using var brush = new SolidBrush(Color.FromArgb(255, (int)((rgb >> 16) & 0xFF), (int)((rgb >> 8) & 0xFF), (int)(rgb & 0xFF)));
        var pts = new PointF[points.Count];
        for (int i = 0; i < pts.Length; i++) pts[i] = new PointF((float)points[i].X, (float)points[i].Y);
        g.FillPolygon(brush, pts);
    }

    public void Dispose()
    {
        foreach (Font f in fonts.Values) f.Dispose();
        format.Dispose();
    }
}

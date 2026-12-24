namespace Mizan.Core.Receipts;

/// <summary>
/// What a receipt drawing surface must be able to do. The layout below is written once against this
/// interface; the PDF writer (Core) and the Windows printer (App) each implement it.
/// All values are in points (1/72 inch). y is the TOP of a line box.
/// </summary>
public interface IReceiptCanvas
{
    double MeasureText(string text, double size, bool bold);
    double LineHeight(double size);
    void DrawText(string text, double x, double y, double size, bool bold);
    void DrawLine(double x1, double y1, double x2, double y2, double thickness, bool dashed);
    void DrawLogo(double x, double y, double w, double h);
    void FillCircle(double cx, double cy, double r, uint rgb);
    void FillPolygon(IReadOnlyList<(double X, double Y)> points, uint rgb);
}

/// <summary>Size of the logo picture (only its proportions matter).</summary>
public readonly record struct LogoInfo(int Width, int Height);

/// <summary>
/// Draws one complete slip (company header, ticket data, weights, copy caption, developer credit) and returns the Y
/// below it. Long values wrap instead of running off the paper.
/// </summary>
public static class ReceiptSlipLayout
{
    const uint TelegramBlue = 0x229ED9;
    const uint White = 0xFFFFFF;

    public static double Draw(IReceiptCanvas c, ReceiptModel m, string copyCaption, bool compact,
                              double x, double y, double w, LogoInfo? logo, double scale = 1.0)
    {
        double s = scale * (compact ? 0.95 : 1.0);
        double title = 15 * s, sub = 9.5 * s, body = 9 * s, weight = 11 * s, net = 15 * s;
        double gap = 3 * s;

        // heavy rule
        c.DrawLine(x, y, x + w, y, compact ? 1.6 : 2, false);
        y += 5 * s;

        if (logo is { Width: > 0, Height: > 0 } lg)
        {
            double maxW = Math.Min(130 * s, w - 20), maxH = (compact ? 34 : 36) * s;
            double ratio = Math.Min(maxW / lg.Width, maxH / lg.Height);
            double dw = lg.Width * ratio, dh = lg.Height * ratio;
            c.DrawLogo(x + (w - dw) / 2, y, dw, dh);
            y += dh + gap;
        }

        y = Centered(c, m.CompanyName, title, true, x, y, w);
        y = Centered(c, m.Location, sub, false, x, y, w);
        y = Centered(c, m.TelLine, sub, false, x, y, w);
        y += 3 * s;
        c.DrawLine(x, y, x + w, y, 0.8, compact);
        y += 5 * s;

        double labelW = w * (compact ? 0.42 : 0.30);
        foreach (var kv in m.Meta) y = Row(c, kv.Key, kv.Value, body, x, y, w, labelW);
        y += 2 * s;
        c.DrawLine(x, y, x + w, y, 0.8, compact);
        y += 5 * s;
        foreach (var kv in m.Fields) y = Row(c, kv.Key, kv.Value, body, x, y, w, labelW);
        y += 2 * s;
        c.DrawLine(x, y, x + w, y, 0.8, compact);
        y += 5 * s;

        y = Left(c, m.Weighing1, weight, true, x, y, w);
        y = Left(c, m.Weighing2, weight, true, x, y, w);
        y += 3 * s;
        c.DrawLine(x, y, x + w, y, 0.8, compact);
        y += 3 * s;
        y = Centered(c, m.Net, net, true, x, y, w);
        y += 3 * s;
        c.DrawLine(x, y, x + w, y, 0.8, compact);
        y += 5 * s;

        if (!string.IsNullOrEmpty(copyCaption)) y = Centered(c, copyCaption, sub, true, x, y, w);
        y += 2 * s;

        y = DevelopedByFooter(c, m, 8 * s, x, y, w);
        y += 2 * s;
        c.DrawLine(x, y, x + w, y, compact ? 1.6 : 2, false);
        return y + 4 * s;
    }

    /// <summary>Height the slip needs at the given scale (nothing is drawn).</summary>
    public static double Measure(IReceiptCanvas canvas, ReceiptModel m, string caption, bool compact, double w, LogoInfo? logo, double scale)
        => Draw(new DryRunCanvas(canvas), m, caption, compact, 0, 0, w, logo, scale);

    /// <summary>Biggest scale (up to 1.0) at which the slip fits the available height.</summary>
    public static double FitScale(IReceiptCanvas canvas, ReceiptModel m, string caption, bool compact, double w, LogoInfo? logo, double availableHeight)
    {
        double scale = 1.0;
        while (scale > 0.6 && Measure(canvas, m, caption, compact, w, logo, scale) > availableHeight) scale -= 0.04;
        return scale;
    }

    // ---------------------------------------------------------------- pieces
    /// <summary>"Developed by Papi: +251924939752 [telegram icon] t.me/bekaloo" - on two lines when it does not fit on one.</summary>
    static double DevelopedByFooter(IReceiptCanvas c, ReceiptModel m, double size, double x, double y, double w)
    {
        double lh = c.LineHeight(size);
        double icon = size * 1.35;               // diameter of the telegram badge
        double pad = size * 0.5;
        double t1 = c.MeasureText(m.DevelopedBy, size, true);
        double t2 = c.MeasureText(m.TelegramLink, size, false);
        double oneLine = t1 + pad + icon + pad * 0.6 + t2;

        if (oneLine <= w)
        {
            double left = x + (w - oneLine) / 2;
            double mid = y + lh / 2;
            c.DrawText(m.DevelopedBy, left, y, size, true);
            TelegramIcon(c, left + t1 + pad + icon / 2, mid, icon / 2);
            c.DrawText(m.TelegramLink, left + t1 + pad + icon + pad * 0.6, y, size, false);
            return y + lh;
        }

        // narrow paper: credit on the first line, icon + link on the second
        y = Centered(c, m.DevelopedBy, size, true, x, y, w);
        double second = icon + pad * 0.6 + t2;
        double l2 = x + (w - second) / 2;
        TelegramIcon(c, l2 + icon / 2, y + lh / 2, icon / 2);
        c.DrawText(m.TelegramLink, l2 + icon + pad * 0.6, y, size, false);
        return y + lh;
    }

    /// <summary>A blue disc with a white paper plane (drawn from shapes, so it needs no picture file).</summary>
    public static void TelegramIcon(IReceiptCanvas c, double cx, double cy, double r)
    {
        c.FillCircle(cx, cy, r, TelegramBlue);
        // plane outline in a 24 x 24 box, centred on the disc
        (double X, double Y)[] plane =
        {
            (5.4, 11.7), (18.0, 6.6), (15.9, 17.4), (11.9, 14.4), (9.8, 16.9), (9.5, 13.3)
        };
        double k = r / 12.0 * 0.78;
        var pts = new List<(double, double)>(plane.Length);
        foreach (var p in plane) pts.Add((cx + (p.X - 12) * k, cy + (p.Y - 12) * k));
        c.FillPolygon(pts, White);
    }

    static double Centered(IReceiptCanvas c, string text, double size, bool bold, double x, double y, double w)
    {
        if (string.IsNullOrEmpty(text)) return y;
        double lh = c.LineHeight(size);
        foreach (string line in Wrap(c, text, size, bold, w))
        {
            double lw = c.MeasureText(line, size, bold);
            c.DrawText(line, x + Math.Max(0, (w - lw) / 2), y, size, bold);
            y += lh;
        }
        return y;
    }

    static double Left(IReceiptCanvas c, string text, double size, bool bold, double x, double y, double w)
    {
        if (string.IsNullOrEmpty(text)) return y;
        double lh = c.LineHeight(size);
        foreach (string line in Wrap(c, text, size, bold, w))
        {
            c.DrawText(line, x, y, size, bold);
            y += lh;
        }
        return y;
    }

    /// <summary>LABEL : value - the value column wraps; an empty value prints "-".</summary>
    static double Row(IReceiptCanvas c, string label, string value, double size, double x, double y, double w, double labelW)
    {
        string v = string.IsNullOrEmpty(value) ? "-" : value;
        double lh = c.LineHeight(size);
        List<string> labelLines = Wrap(c, label + " :", size, true, labelW - 3);
        List<string> valueLines = Wrap(c, v, size, false, w - labelW);
        int lines = Math.Max(labelLines.Count, valueLines.Count);
        for (int i = 0; i < labelLines.Count; i++) c.DrawText(labelLines[i], x, y + i * lh, size, true);
        for (int i = 0; i < valueLines.Count; i++) c.DrawText(valueLines[i], x + labelW, y + i * lh, size, false);
        return y + lines * lh + size * 0.12;
    }

    /// <summary>Word wrap by measured width; words longer than the line are broken by characters.</summary>
    public static List<string> Wrap(IReceiptCanvas c, string text, double size, bool bold, double maxWidth)
    {
        var lines = new List<string>();
        if (string.IsNullOrEmpty(text)) return lines;
        var current = new System.Text.StringBuilder();

        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string trial = current.Length == 0 ? word : current + " " + word;
            if (c.MeasureText(trial, size, bold) <= maxWidth)
            {
                current.Clear().Append(trial);
                continue;
            }
            if (current.Length > 0) { lines.Add(current.ToString()); current.Clear(); }

            string rest = word;
            while (c.MeasureText(rest, size, bold) > maxWidth && rest.Length > 1)
            {
                int cut = rest.Length - 1;
                while (cut > 1 && c.MeasureText(rest.Substring(0, cut), size, bold) > maxWidth) cut--;
                lines.Add(rest.Substring(0, cut));
                rest = rest.Substring(cut);
            }
            current.Append(rest);
        }
        if (current.Length > 0) lines.Add(current.ToString());
        if (lines.Count == 0) lines.Add(text);
        return lines;
    }

    /// <summary>Measures like the real canvas but draws nothing.</summary>
    sealed class DryRunCanvas : IReceiptCanvas
    {
        readonly IReceiptCanvas inner;
        public DryRunCanvas(IReceiptCanvas inner) { this.inner = inner; }
        public double MeasureText(string text, double size, bool bold) => inner.MeasureText(text, size, bold);
        public double LineHeight(double size) => inner.LineHeight(size);
        public void DrawText(string text, double x, double y, double size, bool bold) { }
        public void DrawLine(double x1, double y1, double x2, double y2, double thickness, bool dashed) { }
        public void DrawLogo(double x, double y, double w, double h) { }
        public void FillCircle(double cx, double cy, double r, uint rgb) { }
        public void FillPolygon(IReadOnlyList<(double X, double Y)> points, uint rgb) { }
    }
}

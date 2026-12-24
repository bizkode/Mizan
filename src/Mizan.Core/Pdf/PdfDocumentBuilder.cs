using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Mizan.Core.Pdf;

/// <summary>
/// A small, dependency-free PDF 1.5 writer: pages, text (embedded TrueType, so Amharic works), lines,
/// rectangles, polygons, circles and JPEG images. Coordinates are in points with the origin at the TOP-LEFT
/// of the page (y grows downward), which is how page layouts are normally thought about.
/// </summary>
public sealed class PdfDocumentBuilder
{
    readonly PdfFontSet fonts;
    readonly List<PdfPageBuilder> pages = new();
    readonly List<(byte[] Data, int Width, int Height, int Components)> images = new();

    public PdfFontSet Fonts => fonts;

    public PdfDocumentBuilder(PdfFontSet fonts) { this.fonts = fonts; }

    public int PageCount => pages.Count;

    public PdfPageBuilder AddPage(double width, double height)
    {
        var p = new PdfPageBuilder(this, width, height);
        pages.Add(p);
        return p;
    }

    /// <summary>Registers a JPEG once; draw it on any page with <see cref="PdfPageBuilder.Image"/>.</summary>
    public int AddJpeg(byte[] jpeg)
    {
        (int w, int h, int comps) = ReadJpegInfo(jpeg);
        images.Add((jpeg, w, h, comps));
        return images.Count - 1;
    }

    public (int Width, int Height) ImageSize(int imageId) => (images[imageId].Width, images[imageId].Height);

    static (int W, int H, int Comps) ReadJpegInfo(byte[] d)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8) throw new InvalidDataException("Not a JPEG image.");
        int i = 2;
        while (i + 9 < d.Length)
        {
            if (d[i] != 0xFF) { i++; continue; }
            int marker = d[i + 1];
            if (marker == 0xFF) { i++; continue; }
            if (marker == 0xD8 || (marker >= 0xD0 && marker <= 0xD7) || marker == 0x01) { i += 2; continue; }
            int len = (d[i + 2] << 8) | d[i + 3];
            bool sof = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
            if (sof)
            {
                int h = (d[i + 5] << 8) | d[i + 6];
                int w = (d[i + 7] << 8) | d[i + 8];
                return (w, h, d[i + 9]);
            }
            i += 2 + len;
        }
        throw new InvalidDataException("JPEG size not found.");
    }

    // ------------------------------------------------------------------ save
    public byte[] Save()
    {
        using var ms = new MemoryStream();
        var offsets = new List<long>();    // offsets[n-1] = byte offset of object n

        void Begin(int id)
        {
            while (offsets.Count < id) offsets.Add(0);
            offsets[id - 1] = ms.Position;
            Write(ms, id + " 0 obj\n");
        }
        void End() => Write(ms, "endobj\n");
        void Stream(int id, string dict, byte[] data, bool compress)
        {
            byte[] body = compress ? Deflate(data) : data;
            Begin(id);
            Write(ms, "<< " + dict + (compress ? " /Filter /FlateDecode" : "") + " /Length " + body.Length + " >>\nstream\n");
            ms.Write(body, 0, body.Length);
            Write(ms, "\nendstream\n");
            End();
        }

        Write(ms, "%PDF-1.5\n");
        ms.Write(new byte[] { (byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n' });

        // object numbering: 1 catalog, 2 page tree, then fonts, images, and per page (content, page)
        int next = 3;
        var fontObjects = new Dictionary<TrueTypeFont, FontObjects>();
        foreach (PdfPageBuilder p in pages)
            foreach (TrueTypeFont f in p.UsedFonts)
                if (!fontObjects.ContainsKey(f))
                {
                    fontObjects[f] = new FontObjects(next, next + 1, next + 2, next + 3, next + 4);
                    next += 5;
                }
        var imageIds = new int[images.Count];
        for (int i = 0; i < images.Count; i++) imageIds[i] = next++;
        var pageIds = new int[pages.Count];
        var contentIds = new int[pages.Count];
        for (int i = 0; i < pages.Count; i++) { contentIds[i] = next++; pageIds[i] = next++; }

        Begin(1);
        Write(ms, "<< /Type /Catalog /Pages 2 0 R >>\n");
        End();

        Begin(2);
        Write(ms, "<< /Type /Pages /Count " + pages.Count + " /Kids [" +
                  string.Join(" ", pageIds.Select(id => id + " 0 R")) + "] >>\n");
        End();

        // fonts
        foreach (var (font, ids) in fontObjects)
        {
            var used = new SortedDictionary<int, int>();   // glyph -> code point
            foreach (PdfPageBuilder p in pages)
                if (p.UsedGlyphs.TryGetValue(font, out var map))
                    foreach (var kv in map) used[kv.Key] = kv.Value;

            string baseName = font.Name.Replace(' ', '-');

            Begin(ids.Type0);
            Write(ms, "<< /Type /Font /Subtype /Type0 /BaseFont /" + baseName + " /Encoding /Identity-H /DescendantFonts [" +
                      ids.Cid + " 0 R] /ToUnicode " + ids.ToUnicode + " 0 R >>\n");
            End();

            var w = new StringBuilder();
            foreach (var kv in used)
                w.Append(kv.Key).Append(" [").Append(Num(font.Advance(kv.Key) * 1000.0 / font.UnitsPerEm)).Append("] ");
            Begin(ids.Cid);
            Write(ms, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /" + baseName +
                      " /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor " + ids.Descriptor +
                      " 0 R /DW 1000 /W [" + w + "] /CIDToGIDMap /Identity >>\n");
            End();

            double k = 1000.0 / font.UnitsPerEm;
            Begin(ids.Descriptor);
            Write(ms, "<< /Type /FontDescriptor /FontName /" + baseName + " /Flags 32 /FontBBox [" +
                      Num(font.XMin * k) + " " + Num(font.YMin * k) + " " + Num(font.XMax * k) + " " + Num(font.YMax * k) +
                      "] /ItalicAngle 0 /Ascent " + Num(font.Ascent * k) + " /Descent " + Num(font.Descent * k) +
                      " /CapHeight " + Num(font.CapHeight * k) + " /StemV " + (font.Name.Contains("Bold") ? 140 : 80) +
                      " /FontFile2 " + ids.File + " 0 R >>\n");
            End();

            Stream(ids.File, "/Length1 " + font.Data.Length, font.Data, compress: true);
            Stream(ids.ToUnicode, "", Encoding.ASCII.GetBytes(BuildToUnicode(used)), compress: true);
        }

        // images
        for (int i = 0; i < images.Count; i++)
        {
            var img = images[i];
            string cs = img.Components == 1 ? "/DeviceGray" : img.Components == 4 ? "/DeviceCMYK" : "/DeviceRGB";
            string decode = img.Components == 4 ? " /Decode [1 0 1 0 1 0 1 0]" : "";
            Stream(imageIds[i], "/Type /XObject /Subtype /Image /Width " + img.Width + " /Height " + img.Height +
                                " /ColorSpace " + cs + " /BitsPerComponent 8 /Filter /DCTDecode" + decode,
                   img.Data, compress: false);
        }

        // pages
        for (int i = 0; i < pages.Count; i++)
        {
            PdfPageBuilder p = pages[i];
            Stream(contentIds[i], "", Encoding.ASCII.GetBytes(p.Content), compress: true);

            var res = new StringBuilder("<< /Font <<");
            foreach (var kv in p.FontNames) res.Append(" /").Append(kv.Value).Append(' ').Append(fontObjects[kv.Key].Type0).Append(" 0 R");
            res.Append(" >> /XObject <<");
            foreach (int imgId in p.UsedImages) res.Append(" /Im").Append(imgId).Append(' ').Append(imageIds[imgId]).Append(" 0 R");
            res.Append(" >> >>");

            Begin(pageIds[i]);
            Write(ms, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + Num(p.Width) + " " + Num(p.Height) + "] /Resources " + res +
                      " /Contents " + contentIds[i] + " 0 R >>\n");
            End();
        }

        // cross-reference table
        long xref = ms.Position;
        int count = next;
        Write(ms, "xref\n0 " + count + "\n0000000000 65535 f \n");
        for (int id = 1; id < count; id++)
            Write(ms, offsets[id - 1].ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
        Write(ms, "trailer\n<< /Size " + count + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
        return ms.ToArray();
    }

    public void Save(string path) => File.WriteAllBytes(path, Save());

    sealed record FontObjects(int Type0, int Cid, int Descriptor, int File, int ToUnicode);

    static string BuildToUnicode(SortedDictionary<int, int> glyphToCodePoint)
    {
        var sb = new StringBuilder();
        sb.Append("/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n");
        sb.Append("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n");
        sb.Append("/CMapName /Adobe-Identity-UCS def /CMapType 2 def\n");
        sb.Append("1 begincodespacerange <0000> <FFFF> endcodespacerange\n");
        var entries = glyphToCodePoint.ToList();
        for (int i = 0; i < entries.Count; i += 100)
        {
            var chunk = entries.Skip(i).Take(100).ToList();
            sb.Append(chunk.Count).Append(" beginbfchar\n");
            foreach (var e in chunk)
            {
                string uni = char.ConvertFromUtf32(e.Value);
                var hex = new StringBuilder();
                foreach (char c in uni) hex.Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                sb.Append('<').Append(e.Key.ToString("X4", CultureInfo.InvariantCulture)).Append("> <").Append(hex).Append(">\n");
            }
            sb.Append("endbfchar\n");
        }
        sb.Append("endcmap CMapName currentdict /CMap defineresource pop end end\n");
        return sb.ToString();
    }

    static byte[] Deflate(byte[] data)
    {
        using var output = new MemoryStream();
        using (var z = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data, 0, data.Length);
        return output.ToArray();
    }

    static void Write(Stream s, string text)
    {
        byte[] b = Encoding.Latin1.GetBytes(text);
        s.Write(b, 0, b.Length);
    }

    internal static string Num(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}

/// <summary>One page. Create with <see cref="PdfDocumentBuilder.AddPage"/>.</summary>
public sealed class PdfPageBuilder
{
    readonly PdfDocumentBuilder doc;
    readonly StringBuilder content = new();
    readonly Dictionary<TrueTypeFont, string> fontNames = new();
    readonly Dictionary<TrueTypeFont, Dictionary<int, int>> usedGlyphs = new();
    readonly SortedSet<int> usedImages = new();

    public double Width { get; }
    public double Height { get; }

    internal PdfPageBuilder(PdfDocumentBuilder doc, double width, double height)
    {
        this.doc = doc;
        Width = width;
        Height = height;
    }

    internal string Content => content.ToString();
    internal IEnumerable<TrueTypeFont> UsedFonts => fontNames.Keys;
    internal Dictionary<TrueTypeFont, string> FontNames => fontNames;
    internal Dictionary<TrueTypeFont, Dictionary<int, int>> UsedGlyphs => usedGlyphs;
    internal IEnumerable<int> UsedImages => usedImages;

    static string N(double v) => PdfDocumentBuilder.Num(v);

    static string Rgb(uint rgb) =>
        N(((rgb >> 16) & 0xFF) / 255.0) + " " + N(((rgb >> 8) & 0xFF) / 255.0) + " " + N((rgb & 0xFF) / 255.0);

    double Y(double y) => Height - y;

    // ---------------------------------------------------------------- shapes
    public void FillRect(double x, double y, double w, double h, uint rgb) =>
        content.Append(Rgb(rgb)).Append(" rg ").Append(N(x)).Append(' ').Append(N(Y(y + h))).Append(' ')
               .Append(N(w)).Append(' ').Append(N(h)).Append(" re f\n");

    public void StrokeRect(double x, double y, double w, double h, double thickness, uint rgb) =>
        content.Append(Rgb(rgb)).Append(" RG ").Append(N(thickness)).Append(" w ").Append(N(x)).Append(' ').Append(N(Y(y + h)))
               .Append(' ').Append(N(w)).Append(' ').Append(N(h)).Append(" re S\n");

    public void Line(double x1, double y1, double x2, double y2, double thickness, uint rgb, bool dashed = false)
    {
        content.Append(Rgb(rgb)).Append(" RG ").Append(N(thickness)).Append(" w ");
        content.Append(dashed ? "[3 2] 0 d " : "[] 0 d ");
        content.Append(N(x1)).Append(' ').Append(N(Y(y1))).Append(" m ").Append(N(x2)).Append(' ').Append(N(Y(y2))).Append(" l S\n");
    }

    public void FillPolygon(IReadOnlyList<(double X, double Y)> points, uint rgb)
    {
        if (points.Count < 3) return;
        content.Append(Rgb(rgb)).Append(" rg ");
        for (int i = 0; i < points.Count; i++)
            content.Append(N(points[i].X)).Append(' ').Append(N(Y(points[i].Y))).Append(i == 0 ? " m " : " l ");
        content.Append("h f\n");
    }

    public void FillCircle(double cx, double cy, double r, uint rgb)
    {
        const double k = 0.5522847498;
        double x = cx, y = Y(cy), c = r * k;
        content.Append(Rgb(rgb)).Append(" rg ");
        content.Append(N(x + r)).Append(' ').Append(N(y)).Append(" m ");
        content.Append(N(x + r)).Append(' ').Append(N(y + c)).Append(' ').Append(N(x + c)).Append(' ').Append(N(y + r)).Append(' ').Append(N(x)).Append(' ').Append(N(y + r)).Append(" c ");
        content.Append(N(x - c)).Append(' ').Append(N(y + r)).Append(' ').Append(N(x - r)).Append(' ').Append(N(y + c)).Append(' ').Append(N(x - r)).Append(' ').Append(N(y)).Append(" c ");
        content.Append(N(x - r)).Append(' ').Append(N(y - c)).Append(' ').Append(N(x - c)).Append(' ').Append(N(y - r)).Append(' ').Append(N(x)).Append(' ').Append(N(y - r)).Append(" c ");
        content.Append(N(x + c)).Append(' ').Append(N(y - r)).Append(' ').Append(N(x + r)).Append(' ').Append(N(y - c)).Append(' ').Append(N(x + r)).Append(' ').Append(N(y)).Append(" c h f\n");
    }

    public void Image(int imageId, double x, double y, double w, double h)
    {
        usedImages.Add(imageId);
        content.Append("q ").Append(N(w)).Append(" 0 0 ").Append(N(h)).Append(' ').Append(N(x)).Append(' ').Append(N(Y(y + h)))
               .Append(" cm /Im").Append(imageId).Append(" Do Q\n");
    }

    // ------------------------------------------------------------------ text
    public static double LineHeight(double size) => size * 1.25;

    public double MeasureText(string text, double size, bool bold) => doc.Fonts.Measure(text, size, bold);

    /// <summary>Left-aligned text. <paramref name="y"/> is the top of the line box (see <see cref="LineHeight"/>).</summary>
    public void Text(string text, double x, double y, double size, bool bold, uint rgb)
    {
        if (string.IsNullOrEmpty(text)) return;
        double baseline = Y(y + size * 0.95);
        content.Append("BT ").Append(Rgb(rgb)).Append(" rg ").Append(N(x)).Append(' ').Append(N(baseline)).Append(" Td ");

        foreach (var (font, run) in doc.Fonts.Split(text, bold))
        {
            if (!fontNames.TryGetValue(font, out string? name))
            {
                name = "F" + (fontNames.Count + 1);
                fontNames[font] = name;
                usedGlyphs[font] = new Dictionary<int, int>();
            }
            content.Append('/').Append(name).Append(' ').Append(N(size)).Append(" Tf <");
            for (int i = 0; i < run.Length; i++)
            {
                int cp = char.ConvertToUtf32(run, i);
                if (char.IsHighSurrogate(run[i])) i++;
                int glyph = font.GlyphFor(cp);
                usedGlyphs[font][glyph] = cp;
                content.Append(glyph.ToString("X4", CultureInfo.InvariantCulture));
            }
            content.Append("> Tj ");
        }
        content.Append("ET\n");
    }

    public void TextRight(string text, double rightX, double y, double size, bool bold, uint rgb) =>
        Text(text, rightX - MeasureText(text, size, bold), y, size, bold, rgb);

    public void TextCentered(string text, double centerX, double y, double size, bool bold, uint rgb) =>
        Text(text, centerX - MeasureText(text, size, bold) / 2, y, size, bold, rgb);
}

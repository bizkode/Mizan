using System.Buffers.Binary;

namespace Mizan.Core.Pdf;

/// <summary>
/// Minimal TrueType reader: just what a PDF writer needs (character -> glyph, glyph widths, font metrics).
/// Supports cmap formats 4 and 12, which covers Latin and Ethiopic (Amharic) fonts.
/// </summary>
public sealed class TrueTypeFont
{
    public byte[] Data { get; }
    public string Name { get; }
    public int UnitsPerEm { get; private set; }
    public int Ascent { get; private set; }
    public int Descent { get; private set; }
    public int CapHeight { get; private set; }
    public int XMin { get; private set; }
    public int YMin { get; private set; }
    public int XMax { get; private set; }
    public int YMax { get; private set; }
    public int GlyphCount { get; private set; }

    readonly Dictionary<string, (int Offset, int Length)> tables = new();
    ushort[] advances = Array.Empty<ushort>();
    readonly Dictionary<int, int> cmap = new();

    public TrueTypeFont(string name, byte[] data)
    {
        Name = name;
        Data = data;
        ReadDirectory();
        ReadHead();
        ReadHhea();
        ReadMaxp();
        ReadHmtx();
        ReadCmap();
        ReadOs2();
    }

    /// <summary>Glyph index for a Unicode code point, or 0 when the font does not have it.</summary>
    public int GlyphFor(int codePoint) => cmap.TryGetValue(codePoint, out int g) ? g : 0;

    public bool Has(int codePoint) => cmap.ContainsKey(codePoint);

    /// <summary>Advance width in font units.</summary>
    public int Advance(int glyph)
    {
        if (advances.Length == 0) return UnitsPerEm / 2;
        return advances[glyph < advances.Length ? glyph : advances.Length - 1];
    }

    // ---------------------------------------------------------------- tables
    static ushort U16(byte[] d, int o) => BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(o, 2));
    static short S16(byte[] d, int o) => BinaryPrimitives.ReadInt16BigEndian(d.AsSpan(o, 2));
    static uint U32(byte[] d, int o) => BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(o, 4));

    void ReadDirectory()
    {
        // 'ttcf' collections and OpenType-CFF ('OTTO') are not supported: PDF needs TrueType outlines here
        uint tag = U32(Data, 0);
        if (tag != 0x00010000 && tag != 0x74727565)
            throw new InvalidDataException("Font '" + Name + "' is not a TrueType (glyf) font.");
        int n = U16(Data, 4);
        for (int i = 0; i < n; i++)
        {
            int p = 12 + i * 16;
            string t = System.Text.Encoding.ASCII.GetString(Data, p, 4);
            tables[t] = ((int)U32(Data, p + 8), (int)U32(Data, p + 12));
        }
    }

    int Table(string tag) =>
        tables.TryGetValue(tag, out var t) ? t.Offset : throw new InvalidDataException("Font '" + Name + "' has no '" + tag + "' table.");

    void ReadHead()
    {
        int o = Table("head");
        UnitsPerEm = U16(Data, o + 18);
        XMin = S16(Data, o + 36); YMin = S16(Data, o + 38);
        XMax = S16(Data, o + 40); YMax = S16(Data, o + 42);
        if (UnitsPerEm == 0) UnitsPerEm = 1000;
    }

    int hMetricCount;

    void ReadHhea()
    {
        int o = Table("hhea");
        Ascent = S16(Data, o + 4);
        Descent = S16(Data, o + 6);
        hMetricCount = U16(Data, o + 34);
    }

    void ReadMaxp() => GlyphCount = U16(Data, Table("maxp") + 4);

    void ReadHmtx()
    {
        int o = Table("hmtx");
        advances = new ushort[hMetricCount];
        for (int i = 0; i < hMetricCount; i++) advances[i] = U16(Data, o + i * 4);
    }

    void ReadOs2()
    {
        CapHeight = (int)(Ascent * 0.72);
        if (!tables.TryGetValue("OS/2", out var t) || t.Length < 90) return;
        int version = U16(Data, t.Offset);
        if (version >= 2)
        {
            int cap = S16(Data, t.Offset + 88);
            if (cap > 0) CapHeight = cap;
        }
    }

    void ReadCmap()
    {
        int o = Table("cmap");
        int count = U16(Data, o + 2);
        int best = -1, bestRank = -1;
        for (int i = 0; i < count; i++)
        {
            int platform = U16(Data, o + 4 + i * 8);
            int encoding = U16(Data, o + 6 + i * 8);
            int offset = (int)U32(Data, o + 8 + i * 8);
            int format = U16(Data, o + offset);
            int rank = -1;
            if (platform == 3 && encoding == 10 && format == 12) rank = 4;
            else if (platform == 0 && format == 12) rank = 3;
            else if (platform == 3 && encoding == 1 && format == 4) rank = 2;
            else if (platform == 0 && format == 4) rank = 1;
            if (rank > bestRank) { bestRank = rank; best = o + offset; }
        }
        if (best < 0) throw new InvalidDataException("Font '" + Name + "' has no usable Unicode cmap.");

        int fmt = U16(Data, best);
        if (fmt == 12) ReadCmap12(best); else ReadCmap4(best);
    }

    void ReadCmap12(int o)
    {
        uint groups = U32(Data, o + 12);
        for (uint g = 0; g < groups; g++)
        {
            int p = o + 16 + (int)g * 12;
            uint start = U32(Data, p), end = U32(Data, p + 4), glyph = U32(Data, p + 8);
            for (uint c = start; c <= end && c - start < 0x10000; c++)
                cmap[(int)c] = (int)(glyph + (c - start));
        }
    }

    void ReadCmap4(int o)
    {
        int segCount = U16(Data, o + 6) / 2;
        int endCodes = o + 14;
        int startCodes = endCodes + segCount * 2 + 2;
        int idDeltas = startCodes + segCount * 2;
        int idRangeOffsets = idDeltas + segCount * 2;
        for (int s = 0; s < segCount; s++)
        {
            int end = U16(Data, endCodes + s * 2);
            int start = U16(Data, startCodes + s * 2);
            int delta = S16(Data, idDeltas + s * 2);
            int rangeOffset = U16(Data, idRangeOffsets + s * 2);
            if (start == 0xFFFF) continue;
            for (int c = start; c <= end; c++)
            {
                int glyph;
                if (rangeOffset == 0) glyph = (c + delta) & 0xFFFF;
                else
                {
                    int gp = idRangeOffsets + s * 2 + rangeOffset + (c - start) * 2;
                    if (gp + 2 > Data.Length) continue;
                    glyph = U16(Data, gp);
                    if (glyph != 0) glyph = (glyph + delta) & 0xFFFF;
                }
                if (glyph != 0) cmap[c] = glyph;
            }
        }
    }
}

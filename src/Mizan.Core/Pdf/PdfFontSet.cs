namespace Mizan.Core.Pdf;

/// <summary>
/// The fonts a PDF can use: a Latin font and an Ethiopic (Amharic) font, each in regular and bold.
/// Every character is drawn with the first font that has it, so Amharic names and English labels can sit in one line.
/// </summary>
public sealed class PdfFontSet
{
    public const string LatinRegular = "NotoSans-Regular";
    public const string LatinBold = "NotoSans-Bold";
    public const string EthiopicRegular = "NotoSansEthiopic-Regular";
    public const string EthiopicBold = "NotoSansEthiopic-Bold";

    readonly Func<string, byte[]> loader;
    readonly Dictionary<string, TrueTypeFont> cache = new();

    /// <param name="loader">Returns the bytes of a font file by its name (e.g. "NotoSans-Regular").</param>
    public PdfFontSet(Func<string, byte[]> loader) { this.loader = loader; }

    public static PdfFontSet FromDirectory(string directory) =>
        new(name => File.ReadAllBytes(Path.Combine(directory, name + ".ttf")));

    public TrueTypeFont Get(string name)
    {
        if (!cache.TryGetValue(name, out TrueTypeFont? f))
        {
            f = new TrueTypeFont(name, loader(name));
            cache[name] = f;
        }
        return f;
    }

    TrueTypeFont Primary(bool bold) => Get(bold ? LatinBold : LatinRegular);
    TrueTypeFont Fallback(bool bold) => Get(bold ? EthiopicBold : EthiopicRegular);

    /// <summary>Splits text into runs, each drawn with one font.</summary>
    public List<(TrueTypeFont Font, string Text)> Split(string text, bool bold)
    {
        var runs = new List<(TrueTypeFont, string)>();
        if (string.IsNullOrEmpty(text)) return runs;

        TrueTypeFont primary = Primary(bold);
        TrueTypeFont? fallback = null;
        var sb = new System.Text.StringBuilder();
        TrueTypeFont? current = null;

        for (int i = 0; i < text.Length; i++)
        {
            int cp = char.ConvertToUtf32(text, i);
            if (char.IsHighSurrogate(text[i])) i++;
            if (cp == '\r' || cp == '\n' || cp == '\t') cp = ' ';

            TrueTypeFont font = primary;
            if (!primary.Has(cp))
            {
                fallback ??= Fallback(bold);
                if (fallback.Has(cp)) font = fallback;
                else cp = primary.Has('?') ? '?' : ' ';
            }

            if (current != null && !ReferenceEquals(current, font))
            {
                runs.Add((current, sb.ToString()));
                sb.Clear();
            }
            current = font;
            sb.Append(char.ConvertFromUtf32(cp));
        }
        if (current != null && sb.Length > 0) runs.Add((current, sb.ToString()));
        return runs;
    }

    /// <summary>Width of the text in points at the given size.</summary>
    public double Measure(string text, double size, bool bold)
    {
        double total = 0;
        foreach (var (font, run) in Split(text, bold))
        {
            for (int i = 0; i < run.Length; i++)
            {
                int cp = char.ConvertToUtf32(run, i);
                if (char.IsHighSurrogate(run[i])) i++;
                total += font.Advance(font.GlyphFor(cp)) * size / font.UnitsPerEm;
            }
        }
        return total;
    }
}

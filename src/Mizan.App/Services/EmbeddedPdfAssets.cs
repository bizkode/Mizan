using Avalonia.Platform;
using Mizan.Core.Pdf;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.App.Services;

/// <summary>
/// The fonts for PDFs and printing (read from the files compiled into the program, Assets/Fonts) and the receipt logo.
/// The logo is the company's own, chosen in Master data > Company and kept in the database; it is read each time a
/// receipt is drawn, so a new logo is printed from the next receipt on.
/// </summary>
public sealed class EmbeddedPdfAssets : IPdfAssets
{
    const string Root = "avares://Mizan/Assets/";
    readonly Func<byte[]?> companyLogo;

    /// <param name="companyLogo">Gives the company's logo (JPEG bytes), or null when it has none.</param>
    public EmbeddedPdfAssets(Func<byte[]?> companyLogo) { this.companyLogo = companyLogo; }

    public PdfFontSet Fonts { get; } = new(name => Read("Fonts/" + name + ".ttf"));

    public byte[]? LogoJpeg
    {
        get
        {
            try { return companyLogo(); }
            catch { return null; }   // a receipt without the logo is better than no receipt
        }
    }

    static byte[] Read(string relative)
    {
        using Stream stream = AssetLoader.Open(new Uri(Root + relative));
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}

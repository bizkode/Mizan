using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.App.Services;

/// <summary>
/// Prepares the company's picture for receipts: any JPG or PNG is put on a white background (receipts are printed on white
/// paper, and PNG transparency would print black), shrunk to at most 900 x 360 pixels and stored as a JPEG.
/// </summary>
public sealed class WindowsLogoImages : ILogoImages
{
    const int MaxWidth = 900, MaxHeight = 360;

    public byte[]? ToReceiptLogo(string path)
    {
        try
        {
            using Image source = Image.FromFile(path);
            double scale = Math.Min(1.0, Math.Min((double)MaxWidth / source.Width, (double)MaxHeight / source.Height));
            int w = Math.Max(1, (int)Math.Round(source.Width * scale));
            int h = Math.Max(1, (int)Math.Round(source.Height * scale));

            using var canvas = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, new Rectangle(0, 0, w, h));
            }

            ImageCodecInfo jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using var options = new EncoderParameters(1);
            options.Param[0] = new EncoderParameter(Encoder.Quality, 90L);
            using var output = new MemoryStream();
            canvas.Save(output, jpeg, options);
            return output.ToArray();
        }
        catch
        {
            return null;   // not a picture (or a damaged one): the screen says so
        }
    }
}

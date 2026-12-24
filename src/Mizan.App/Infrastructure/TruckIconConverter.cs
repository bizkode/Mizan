using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Mizan.Core.Domain;

namespace Mizan.App.Infrastructure;

/// <summary>
/// Turns a truck type (<see cref="TruckTypes"/>, for example "ISUZU_FSR") into its picture (Assets/Trucks/*.png, drawn facing right).
/// Every picture is decoded once, at the size the screens need, and then shared: choosing a truck or scrolling a list never reads a file again.
/// </summary>
public sealed class TruckIconConverter : IValueConverter
{
    public static readonly TruckIconConverter Instance = new();

    /// <summary>The pictures are 360 px wide; 240 px is sharp on a high-DPI screen and four of them cost under 0.5 MB of memory together.</summary>
    const int DecodeWidth = 240;

    static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.Ordinal);
    static readonly object Gate = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string key ? Load(key) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    /// <summary>The picture of one truck type, or null for "other" (which has none) and for an unknown type.</summary>
    public static Bitmap? Load(string key)
    {
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out Bitmap? known)) return known;
            Bitmap? bitmap = Decode(FileName(key));
            Cache[key] = bitmap;
            return bitmap;
        }
    }

    static string? FileName(string key) => key switch
    {
        TruckTypes.Isuzu => "isuzu",
        TruckTypes.IsuzuFsr => "isuzu_fsr",
        TruckTypes.Container => "container",
        TruckTypes.SinoTrailer => "sino_trailer",
        _ => null
    };

    static Bitmap? Decode(string? file)
    {
        if (file == null) return null;
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://Mizan/Assets/Trucks/" + file + ".png"));
            return Bitmap.DecodeToWidth(stream, DecodeWidth, BitmapInterpolationMode.HighQuality);
        }
        catch { return null; }   // a missing picture leaves the tile with its name only; it never stops the screen
    }
}

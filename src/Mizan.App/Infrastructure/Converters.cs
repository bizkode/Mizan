using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Mizan.ViewModels.Shell;

namespace Mizan.App.Infrastructure;

/// <summary>Turns the traffic-light state of the scale (<see cref="LinkTone"/>) into a colour.</summary>
public sealed class ToneBrushConverter : IValueConverter
{
    public static readonly ToneBrushConverter Instance = new();

    static readonly IBrush Good = new SolidColorBrush(Color.Parse("#22A861"));
    static readonly IBrush Warn = new SolidColorBrush(Color.Parse("#F5B014"));
    static readonly IBrush Bad = new SolidColorBrush(Color.Parse("#E5484D"));
    static readonly IBrush Neutral = new SolidColorBrush(Color.Parse("#7B8794"));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        LinkTone.Good => Good,
        LinkTone.Warning => Warn,
        LinkTone.Bad => Bad,
        _ => Neutral
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>"true" when the text is the same as the converter parameter (used to mark the selected segment of a switch).</summary>
public sealed class EqualsConverter : IValueConverter
{
    public static readonly EqualsConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Equals(value?.ToString(), parameter?.ToString());

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Shows picture bytes (the company logo) as an image; nothing when there are none or they cannot be read.</summary>
public sealed class BytesToBitmapConverter : IValueConverter
{
    public static readonly BytesToBitmapConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not byte[] bytes || bytes.Length == 0) return null;
        try { using var stream = new MemoryStream(bytes); return new Bitmap(stream); }
        catch { return null; }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

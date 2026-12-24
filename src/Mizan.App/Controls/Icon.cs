using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;

namespace Mizan.App.Controls;

/// <summary>
/// A line icon: <c>&lt;c:Icon Key="scale" Width="20" Height="20" /&gt;</c>. The shape comes from the resource <c>Icon.scale</c>
/// (Styles/Icons.axaml, drawn on a 24 x 24 grid). It takes the text colour (Foreground) of whatever it sits in (buttons, menu items,
/// selected rows), so it is always as visible as the text next to it - in light mode, dark mode and on hover.
/// </summary>
public sealed class Icon : TemplatedControl
{
    public static readonly StyledProperty<string?> KeyProperty =
        AvaloniaProperty.Register<Icon, string?>(nameof(Key));

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<Icon, double>(nameof(StrokeThickness), 2.0);

    const double Grid = 24.0;
    const double DefaultSize = 20.0;
    static readonly Dictionary<string, Geometry?> Cache = new(StringComparer.Ordinal);

    Geometry? geometry;

    static Icon()
    {
        AffectsRender<Icon>(KeyProperty, ForegroundProperty, StrokeThicknessProperty);   // ForegroundProperty comes from TemplatedControl and is inherited from the parent
        KeyProperty.Changed.AddClassHandler<Icon>((icon, _) => icon.Resolve());
    }

    public string? Key { get => GetValue(KeyProperty); set => SetValue(KeyProperty, value); }
    /// <summary>Line width on the 24-unit grid (2 = regular).</summary>
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (geometry == null) Resolve();
    }

    void Resolve()
    {
        geometry = Find(Key);
        InvalidateVisual();
    }

    static Geometry? Find(string? key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (Cache.TryGetValue(key, out Geometry? known) && known != null) return known;

        Geometry? found = null;
        var app = Application.Current;
        if (app != null && app.TryGetResource("Icon." + key, ThemeVariant.Default, out object? value))
            found = value as Geometry;
        if (found != null) Cache[key] = found;   // a missing icon is looked up again later (resources may not be loaded yet)
        return found;
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsNaN(Width) ? DefaultSize : Width, double.IsNaN(Height) ? DefaultSize : Height);

    public override void Render(DrawingContext context)
    {
        Geometry? g = geometry;
        double w = Bounds.Width, h = Bounds.Height;
        if (g == null || w <= 0 || h <= 0) return;

        double scale = Math.Min(w, h) / Grid;
        double offsetX = (w - Grid * scale) / 2, offsetY = (h - Grid * scale) / 2;
        var pen = new Pen(Foreground ?? Brushes.Gray, StrokeThickness, null, PenLineCap.Round, PenLineJoin.Round);

        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offsetX, offsetY)))
            context.DrawGeometry(null, pen, g);
    }
}

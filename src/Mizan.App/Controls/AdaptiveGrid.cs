using Avalonia;
using Avalonia.Controls;

namespace Mizan.App.Controls;

/// <summary>
/// A grid that decides its own number of columns from the width it gets: forms and KPI cards sit side by side on a wide
/// window and stack on a narrow one - no code-behind, no fixed pixel layouts.
/// <code>&lt;c:AdaptiveGrid MinItemWidth="240" MaxColumns="3"&gt;...&lt;/c:AdaptiveGrid&gt;</code>
/// A child with <c>c:AdaptiveGrid.Full="True"</c> always takes a whole row.
/// </summary>
public sealed class AdaptiveGrid : Panel
{
    public static readonly StyledProperty<double> MinItemWidthProperty =
        AvaloniaProperty.Register<AdaptiveGrid, double>(nameof(MinItemWidth), 240);
    public static readonly StyledProperty<int> MaxColumnsProperty =
        AvaloniaProperty.Register<AdaptiveGrid, int>(nameof(MaxColumns), 2);
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<AdaptiveGrid, double>(nameof(Spacing), 10);

    public static readonly AttachedProperty<bool> FullProperty =
        AvaloniaProperty.RegisterAttached<AdaptiveGrid, Control, bool>("Full");

    static AdaptiveGrid()
    {
        AffectsMeasure<AdaptiveGrid>(MinItemWidthProperty, MaxColumnsProperty, SpacingProperty);
        FullProperty.Changed.AddClassHandler<Control>((c, _) => (c.Parent as AdaptiveGrid)?.InvalidateMeasure());
    }

    /// <summary>The narrowest a column may get before the grid uses one column less.</summary>
    public double MinItemWidth { get => GetValue(MinItemWidthProperty); set => SetValue(MinItemWidthProperty, value); }
    public int MaxColumns { get => GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    public static bool GetFull(Control c) => c.GetValue(FullProperty);
    public static void SetFull(Control c, bool value) => c.SetValue(FullProperty, value);

    int ColumnsFor(double width)
    {
        if (double.IsInfinity(width) || double.IsNaN(width)) return Math.Max(1, MaxColumns);
        int fit = (int)Math.Floor((width + Spacing) / (MinItemWidth + Spacing));
        return Math.Clamp(fit, 1, Math.Max(1, MaxColumns));
    }

    /// <summary>Splits the visible children into rows: a "full" child is a row of its own, the others fill rows of N.</summary>
    List<List<Control>> BuildRows(int columns)
    {
        var rows = new List<List<Control>>();
        List<Control>? current = null;
        foreach (Control child in Children)
        {
            if (!child.IsVisible) continue;
            if (GetFull(child))
            {
                rows.Add(new List<Control> { child });
                current = null;
                continue;
            }
            if (current == null || current.Count >= columns)
            {
                current = new List<Control>();
                rows.Add(current);
            }
            current.Add(child);
        }
        return rows;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        int columns = ColumnsFor(availableSize.Width);
        double width = double.IsInfinity(availableSize.Width) ? MinItemWidth * columns + Spacing * (columns - 1) : availableSize.Width;
        double cell = (width - Spacing * (columns - 1)) / columns;

        double height = 0;
        foreach (List<Control> row in BuildRows(columns))
        {
            bool full = row.Count == 1 && GetFull(row[0]);
            double rowHeight = 0;
            foreach (Control child in row)
            {
                child.Measure(new Size(full ? width : cell, double.PositiveInfinity));
                rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            }
            height += rowHeight + Spacing;
        }
        if (height > 0) height -= Spacing;
        foreach (Control child in Children)
            if (!child.IsVisible) child.Measure(new Size(0, 0));
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int columns = ColumnsFor(finalSize.Width);
        double cell = (finalSize.Width - Spacing * (columns - 1)) / columns;

        double y = 0;
        foreach (List<Control> row in BuildRows(columns))
        {
            bool full = row.Count == 1 && GetFull(row[0]);
            double rowHeight = 0;
            foreach (Control child in row) rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);

            for (int i = 0; i < row.Count; i++)
            {
                double x = full ? 0 : i * (cell + Spacing);
                row[i].Arrange(new Rect(x, y, full ? finalSize.Width : cell, rowHeight));
            }
            y += rowHeight + Spacing;
        }
        return finalSize;
    }
}

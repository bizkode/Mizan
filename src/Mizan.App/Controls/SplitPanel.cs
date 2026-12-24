using Avalonia;
using Avalonia.Controls;

namespace Mizan.App.Controls;

/// <summary>
/// Two areas: a main area and a side area of fixed width. When the window is wide they sit side by side; when it is narrow
/// the side area moves below the main area. Used by the weighing screen and the reports screen.
/// <code>&lt;c:SplitPanel SideWidth="380" Breakpoint="1000"&gt; (main) (side) &lt;/c:SplitPanel&gt;</code>
/// </summary>
public sealed class SplitPanel : Panel
{
    public static readonly StyledProperty<double> SideWidthProperty =
        AvaloniaProperty.Register<SplitPanel, double>(nameof(SideWidth), 380);
    public static readonly StyledProperty<double> BreakpointProperty =
        AvaloniaProperty.Register<SplitPanel, double>(nameof(Breakpoint), 960);
    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<SplitPanel, double>(nameof(Gap), 18);

    static SplitPanel() => AffectsMeasure<SplitPanel>(SideWidthProperty, BreakpointProperty, GapProperty);

    public double SideWidth { get => GetValue(SideWidthProperty); set => SetValue(SideWidthProperty, value); }
    /// <summary>Total width from which the two areas sit side by side.</summary>
    public double Breakpoint { get => GetValue(BreakpointProperty); set => SetValue(BreakpointProperty, value); }
    public double Gap { get => GetValue(GapProperty); set => SetValue(GapProperty, value); }

    bool IsWide(double width) => double.IsInfinity(width) || width >= Breakpoint;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count != 2)
        {
            double h = 0, w = 0;
            foreach (Control c in Children)
            {
                c.Measure(availableSize);
                h += c.DesiredSize.Height;
                w = Math.Max(w, c.DesiredSize.Width);
            }
            return new Size(w, h);
        }

        Control main = Children[0], side = Children[1];
        double width = availableSize.Width;
        if (double.IsInfinity(width)) width = Breakpoint;

        if (IsWide(width))
        {
            main.Measure(new Size(Math.Max(0, width - SideWidth - Gap), double.PositiveInfinity));
            side.Measure(new Size(SideWidth, double.PositiveInfinity));
            return new Size(width, Math.Max(main.DesiredSize.Height, side.DesiredSize.Height));
        }

        main.Measure(new Size(width, double.PositiveInfinity));
        side.Measure(new Size(width, double.PositiveInfinity));
        return new Size(width, main.DesiredSize.Height + Gap + side.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children.Count != 2)
        {
            double y0 = 0;
            foreach (Control c in Children)
            {
                c.Arrange(new Rect(0, y0, finalSize.Width, c.DesiredSize.Height));
                y0 += c.DesiredSize.Height;
            }
            return finalSize;
        }

        Control main = Children[0], side = Children[1];
        if (IsWide(finalSize.Width))
        {
            double mainWidth = Math.Max(0, finalSize.Width - SideWidth - Gap);
            main.Arrange(new Rect(0, 0, mainWidth, main.DesiredSize.Height));
            side.Arrange(new Rect(mainWidth + Gap, 0, SideWidth, side.DesiredSize.Height));
        }
        else
        {
            main.Arrange(new Rect(0, 0, finalSize.Width, main.DesiredSize.Height));
            side.Arrange(new Rect(0, main.DesiredSize.Height + Gap, finalSize.Width, side.DesiredSize.Height));
        }
        return finalSize;
    }
}

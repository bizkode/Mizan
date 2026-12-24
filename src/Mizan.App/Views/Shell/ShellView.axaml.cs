using Avalonia.Controls;

namespace Mizan.App.Views.Shell;

/// <summary>The frame around every page: navigation rail, header (clock, scale status, language, theme, user) and the page itself.</summary>
public partial class ShellView : UserControl
{
    /// <summary>Below this width the navigation rail shows icons only.</summary>
    const double CompactBelow = 1120;

    public ShellView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Classes.Set("compact", e.NewSize.Width < CompactBelow);
    }
}

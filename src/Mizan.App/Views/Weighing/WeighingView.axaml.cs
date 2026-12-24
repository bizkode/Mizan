using Avalonia.Controls;

namespace Mizan.App.Views.Weighing;

/// <summary>
/// The weighing screen. All behaviour lives in <c>WeighingViewModel</c>; the only thing done here is giving the
/// "trucks inside" list the height the window has left over, so the page itself never needs a scroll bar.
/// </summary>
public partial class WeighingView : UserControl
{
    /// <summary>Height taken by everything else in the right-hand column (title, buttons, last result, margins).</summary>
    const double OtherSideHeight = 340;

    readonly ListBox? openList;

    public WeighingView()
    {
        InitializeComponent();
        openList = this.FindControl<ListBox>("OpenList");
        SizeChanged += (_, e) =>
        {
            if (openList != null) openList.MaxHeight = Math.Clamp(e.NewSize.Height - OtherSideHeight, 120, 700);
        };
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Mizan.ViewModels;

namespace Mizan.App.Views;

/// <summary>
/// The only window. It owns the two timers that drive the screen: a 1-second clock (header clock, open-ticket times) and a
/// 100 ms tick for the live weight. The serial port itself never touches the screen - the tick just reads its latest value.
/// </summary>
public partial class MainWindow : Window
{
    readonly DispatcherTimer? clockTimer;
    readonly DispatcherTimer? liveTimer;

    public MainWindow() { InitializeComponent(); }

    public MainWindow(RootViewModel root) : this()
    {
        DataContext = root;
        clockTimer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Normal, (_, _) => root.Tick());
        liveTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal, (_, _) => root.TickLive());
        Opened += (_, _) => { FitToScreen(); clockTimer.Start(); liveTimer.Start(); };
        Closed += (_, _) => { clockTimer.Stop(); liveTimer.Stop(); };
    }

    /// <summary>A small monitor (or a high Windows scaling) must never push the window off the screen.</summary>
    void FitToScreen()
    {
        // The screen type is never named here, and "is not { } screen" unwraps it whether Avalonia declares it as a class
        // or as a struct (a nullable struct would need ".Value" - that was the build error).
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen) return;
        double scaling = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var area = screen.WorkingArea;
        double maxWidth = area.Width / scaling;
        double maxHeight = area.Height / scaling;
        if (Width > maxWidth) Width = Math.Max(MinWidth, maxWidth);
        if (Height > maxHeight) Height = Math.Max(MinHeight, maxHeight);
    }
}

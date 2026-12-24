using Avalonia;

namespace Mizan.KeyGen.Ui;

/// <summary>Entry point of the key maker window.</summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    // Also what the Avalonia designer looks for.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<KeyMakerApplication>()
            .UsePlatformDetect()
            // A small form tool: CPU drawing is plenty fast and works on every PC and over remote desktop.
            .With(new Win32PlatformOptions { RenderingMode = new[] { Win32RenderingMode.Software } });
}

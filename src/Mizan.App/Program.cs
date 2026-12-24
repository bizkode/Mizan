using Avalonia;
using Avalonia.Media;

namespace Mizan.App;

/// <summary>
/// Entry point. Options (all optional):
///   --data "D:\folder"    keep the database and settings in another folder
///   --software-render     draw with the CPU (for very old graphics drivers or remote desktop sessions)
/// </summary>
public static class Program
{
    public static string[] CommandLine { get; private set; } = Array.Empty<string>();

    [STAThread]
    public static void Main(string[] args)
    {
        CommandLine = args;
        BuildAvaloniaApp(args).StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaApp(Array.Empty<string>());

    static AppBuilder BuildAvaloniaApp(string[] args)
    {
        bool software = args.Any(a => string.Equals(a, "--software-render", StringComparison.OrdinalIgnoreCase));

        var win32 = new Win32PlatformOptions
        {
            // GPU first (smooth), then software as the fall-back: the program starts on any PC
            RenderingMode = software
                ? new[] { Win32RenderingMode.Software }
                : new[] { Win32RenderingMode.AngleEgl, Win32RenderingMode.Wgl, Win32RenderingMode.Software }
        };

        return AppBuilder.Configure<MizanApplication>()
            .UsePlatformDetect()
            .With(win32)
            // Noto Sans draws Latin text, Noto Sans Ethiopic draws Amharic: bundled, so text looks the same on every PC
            .With(new FontManagerOptions
            {
                DefaultFamilyName = "avares://Mizan/Assets/Fonts#Noto Sans",
                FontFallbacks = new[]
                {
                    new FontFallback { FontFamily = new FontFamily("avares://Mizan/Assets/Fonts#Noto Sans Ethiopic") }
                }
            });
    }
}

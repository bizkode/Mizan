using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Mizan.App.Infrastructure;
using Mizan.App.Views;
using Mizan.Core.Settings;

namespace Mizan.App;

/// <summary>Starts the program: builds the services (<see cref="AppHost"/>), opens the main window, keeps the theme and culture in step with the settings.</summary>
public sealed partial class MizanApplication : Application
{
    AppHost? host;
    MainWindow? mainWindow;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                host = AppHost.Create(Program.CommandLine, () => mainWindow);
                host.Session.SettingsChanged += ApplyAppearance;
                ApplyAppearance();

                mainWindow = new MainWindow(host.Root);
                desktop.MainWindow = mainWindow;
                desktop.Exit += (_, _) => host?.Dispose();
            }
            catch (Exception ex)
            {
                // e.g. the database file cannot be opened: say so in plain words instead of vanishing
                desktop.MainWindow = StartupFailureWindow(ex);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Theme (light / dark) and the calendar's language follow the settings.</summary>
    void ApplyAppearance()
    {
        if (host == null) return;
        AppSettings s = host.Session.Settings;
        RequestedThemeVariant = s.Theme == ThemeChoice.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        UiCulture.Apply(s.Language);
    }

    static Window StartupFailureWindow(Exception ex)
    {
        return new Window
        {
            Title = "Mizan",
            Width = 640,
            Height = 300,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new ScrollViewer
            {
                Padding = new Thickness(28),
                Content = new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 15,
                    Text = "The program could not start.\n\n" + ex.Message +
                           "\n\nCheck that the data folder is writable and that no other copy of the program is running, then start it again."
                }
            }
        };
    }
}

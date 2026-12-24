using Avalonia.Controls;
using Mizan.App.Printing;
using Mizan.App.Services;
using Mizan.Core.Common;
using Mizan.Core.Licensing;
using Mizan.Core.Services;
using Mizan.Core.Settings;
using Mizan.Data;
using Mizan.Scale;
using Mizan.ViewModels;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.App.Infrastructure;

/// <summary>
/// The composition root: the one place that creates the database, the scale connection and every service, and hands them to
/// the view-models. Nothing else in the program creates services, so it is easy to see what depends on what.
/// </summary>
public sealed class AppHost : IDisposable
{
    readonly ScaleConnection scale;

    public AppSession Session { get; }
    public RootViewModel Root { get; }
    public AppPaths Paths { get; }

    AppHost(AppPaths paths, ScaleConnection scaleConnection, AppSession session, RootViewModel root)
    {
        Paths = paths;
        scale = scaleConnection;
        Session = session;
        Root = root;
    }

    /// <param name="commandLine">Program arguments (--data "folder", --software-render).</param>
    /// <param name="mainWindow">Gives the main window to dialogs (it is created after the host).</param>
    public static AppHost Create(string[] commandLine, Func<Window?> mainWindow)
    {
        AppPaths paths = AppPaths.Resolve(commandLine);
        paths.EnsureCreated();

        var settingsFile = new SettingsStore(paths.SettingsFile);
        AppSettings settings = settingsFile.Load();

        SqliteStore store = SqliteStore.Open(paths.DatabaseFile);
        IClock clock = new EthiopiaClock();

        // the serial connection: exactly the same Win32 COM handling as before, only with more settings
        var scale = new ScaleConnection(settings.Serial, settings.Reading, new SerialLog(paths.SerialLogFile));
        scale.Start();

        // The free trial and the activation key. Its state is kept in several places (data folder, ProgramData, the user's
        // AppData), so moving the data folder or deleting one file does not hand out a new trial.
        var license = new LicenseService(
            new FileLicenseStorage(LicenseFiles(paths)), new WindowsMachineId(), new LicenseKeyCodec(LicenseKeys.PublicKey), clock,
            () => store.Run(s => s.Tickets.CountWeighed()));

        var master = new MasterDataService(store, clock, () => license.IsUnlocked(PaidFeature.TruckFees));
        var assets = new EmbeddedPdfAssets(master.GetCompanyLogo);
        var services = new AppServices
        {
            Auth = new AuthService(store, clock),
            Weighing = new WeighingService(store, clock, () => license.IsUnlocked(PaidFeature.TruckFees)),
            Master = master,
            Logos = new WindowsLogoImages(),
            Activity = new ActivityService(store, clock),
            Clock = clock,
            Paths = paths,
            SettingsFile = settingsFile,
            Scale = scale,
            Dialogs = new AvaloniaDialogService(mainWindow),
            Printer = new GdiReceiptPrinter(assets),
            Files = new FileLauncher(),
            Clipboard = new AvaloniaClipboardService(mainWindow),
            License = license,
            Ui = new AvaloniaDispatcher(),
            Background = new ThreadPoolBackground(),
            Pdf = assets,
            BackupDatabase = store.BackupTo
        };

        var session = new AppSession(services);
        var root = new RootViewModel(session);
        return new AppHost(paths, scale, session, root);
    }

    /// <summary>The files that hold the licence state (all written together, any one of them is enough to read it).</summary>
    static string[] LicenseFiles(AppPaths paths) => new[]
    {
        Path.Combine(paths.Root, "license-state.dat"),
        Path.Combine(AppPaths.FolderIn(Environment.SpecialFolder.CommonApplicationData), "sys", "host.dat"),
        Path.Combine(AppPaths.FolderIn(Environment.SpecialFolder.LocalApplicationData), "lic.dat")
    };

    public void Dispose() => scale.Dispose();
}

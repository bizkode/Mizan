using Mizan.Core.Common;
using Mizan.Core.Licensing;
using Mizan.Core.Services;
using Mizan.Core.Settings;
using Mizan.Scale;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels;

/// <summary>
/// Everything a screen may use, created once at start-up (see Program.cs / App.axaml.cs in the App project).
/// Screens never create services themselves; they receive this bundle, which also makes them easy to test.
/// </summary>
public sealed class AppServices
{
    public required AuthService Auth { get; init; }
    public required WeighingService Weighing { get; init; }
    public required MasterDataService Master { get; init; }
    /// <summary>What the administrators do (read by the Super-Admin and the Agent; added to by the services and the screens).</summary>
    public required ActivityService Activity { get; init; }
    public required IClock Clock { get; init; }
    public required AppPaths Paths { get; init; }
    public required SettingsStore SettingsFile { get; init; }
    public required IScaleLink Scale { get; init; }
    public required IDialogService Dialogs { get; init; }
    public required IReceiptPrinter Printer { get; init; }
    public required IFileLauncher Files { get; init; }
    public required IUiDispatcher Ui { get; init; }
    /// <summary>Where slow reads run. The real program uses a pool thread; the default (used by the tests) runs them in place.</summary>
    public IBackground Background { get; init; } = new InlineBackground();
    public required IClipboardService Clipboard { get; init; }
    /// <summary>The free trial and the activation key (paid features).</summary>
    public required LicenseService License { get; init; }
    public required IPdfAssets Pdf { get; init; }
    /// <summary>Prepares a chosen picture as the receipt logo (null when this program cannot read pictures, e.g. the tests).</summary>
    public ILogoImages? Logos { get; init; }
    /// <summary>Makes a consistent copy of the database file (null when the store cannot do it).</summary>
    public Action<string>? BackupDatabase { get; init; }
}

using Mizan.Core.Common;
using Mizan.Core.Licensing;
using Mizan.Core.Pdf;
using Mizan.Core.Receipts;
using Mizan.Core.Settings;
using Mizan.Data;
using Mizan.Scale;
using Mizan.ViewModels;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.SelfCheck;

/// <summary>A clock the test can move.</summary>
sealed class FixedClock : IClock
{
    public DateTime Now { get; set; } = new DateTime(2026, 11, 30, 21, 5, 0);
    public void Advance(TimeSpan by) => Now += by;
}

/// <summary>A scale that shows whatever weight the test says.</summary>
sealed class FakeScaleLink : IScaleLink
{
    public double? Weight { get; set; }
    public bool Stable { get; set; } = true;
    public bool Signal { get; set; } = true;
    public long? Alibi { get; set; }
    public ScaleStatus Status { get; set; } = new(LinkState.Receiving, "COM5", "9600 8N1");
    public IReadOnlyList<string> Ports { get; set; } = new[] { "COM3", "COM5" };
    public string ActivePort => "COM5";
    public int Acknowledged { get; private set; }
    public SerialSettings? LastSerial { get; private set; }

    public event Action<ScaleStatus>? StatusChanged;
    public event Action<IReadOnlyList<string>>? PortsChanged;
    public event Action<string, bool>? LineReceived;
    public event Action? PrintKeyPressed;

    public ScaleReading GetReading() => new() { WeightKg = Weight, HasSignal = Signal && Weight.HasValue, IsStable = Stable, AlibiNr = Alibi, RawLine = Weight?.ToString("0") ?? "" };
    public void AcknowledgeCapture() => Acknowledged++;
    public void Apply(SerialSettings serial, ScaleReadingSettings reading) => LastSerial = serial.Clone();
    public void Rescan() { }
    public void PressPrintKey() => PrintKeyPressed?.Invoke();
    public void RaiseLine(string line, bool valid) => LineReceived?.Invoke(line, valid);
    public void RaiseStatus(ScaleStatus s) { Status = s; StatusChanged?.Invoke(s); }
    public void RaisePorts() => PortsChanged?.Invoke(Ports);
}

sealed class FakeDialogs : IDialogService
{
    public string? PromptAnswer { get; set; } = "wrong truck";
    public bool ConfirmAnswer { get; set; } = true;
    public string? SavePath { get; set; }
    public List<string> Shown { get; } = new();
    /// <summary>How many times a "Save as" window was asked for.</summary>
    public int SaveRequests { get; private set; }

    public Task ShowMessageAsync(string title, string message) { Shown.Add(message); return Task.CompletedTask; }
    public Task<bool> ConfirmAsync(string title, string message, string yesText, string noText) => Task.FromResult(ConfirmAnswer);
    public Task<string?> PromptTextAsync(string title, string message, string okText, string cancelText) => Task.FromResult(PromptAnswer);
    public Task<string?> PickSaveFileAsync(string title, string suggestedName, string extension, string filterName) { SaveRequests++; return Task.FromResult(SavePath); }
    /// <summary>What the next "Open" dialog answers (null = cancelled).</summary>
    public string? OpenPath { get; set; }
    public Task<string?> PickOpenFileAsync(string title, string filterName, IReadOnlyList<string> extensions) => Task.FromResult(OpenPath);
}

sealed class FakePrinter : IReceiptPrinter
{
    public List<ReceiptModel> Printed { get; } = new();
    /// <summary>One entry per batch print job, holding the receipts of that job.</summary>
    public List<IReadOnlyList<ReceiptModel>> PrintedBatches { get; } = new();
    public bool Fail { get; set; }
    public IReadOnlyList<string> GetPrinterNames() => new[] { "Test printer" };
    public Task PrintAsync(ReceiptModel receipt, AppSettings settings)
    {
        if (Fail) throw new InvalidOperationException("no paper");
        Printed.Add(receipt);
        return Task.CompletedTask;
    }
    public Task PrintBatchAsync(IReadOnlyList<ReceiptModel> receipts, AppSettings settings)
    {
        if (Fail) throw new InvalidOperationException("no paper");
        PrintedBatches.Add(receipts.ToList());
        return Task.CompletedTask;
    }
}

sealed class FakeFiles : IFileLauncher
{
    public List<string> Opened { get; } = new();
    public List<string> Urls { get; } = new();
    public void OpenFile(string path) => Opened.Add(path);
    public void RevealFile(string path) => Opened.Add(path);
    public void OpenUrl(string url) => Urls.Add(url);
}

sealed class FakeClipboard : IClipboardService
{
    public string? Text { get; set; }
    public Task SetTextAsync(string text) { Text = text; return Task.CompletedTask; }
    public Task<string?> GetTextAsync() => Task.FromResult(Text);
}

sealed class FakeMachine : IMachineId
{
    public string RawId { get; set; } = "PC-A";
}

/// <summary>Keeps the licence state in memory (the real program keeps it in files).</summary>
sealed class MemoryLicenseStorage : ILicenseStorage
{
    public string?[] Copies { get; } = new string?[3];
    public IReadOnlyList<string?> ReadAll() => Copies.ToList();
    public int WriteAll(string text) { for (int i = 0; i < Copies.Length; i++) Copies[i] = text; return Copies.Length; }
}


sealed class ImmediateDispatcher : IUiDispatcher { public void Post(Action action) => action(); }

/// <summary>The background the screens of a test use. It runs work in place unless a test swaps in something else (see <see cref="DeferredBackground"/>).</summary>
sealed class SwitchBackground : IBackground
{
    public IBackground Inner { get; set; } = new InlineBackground();
    public Task<T> RunAsync<T>(Func<T> work) => Inner.RunAsync(work);
}

/// <summary>Holds every piece of background work until the test releases it, in any order - to check what happens when answers arrive late or out of order.</summary>
sealed class DeferredBackground : IBackground
{
    public List<Action> Pending { get; } = new();
    public Task<T> RunAsync<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>();
        Pending.Add(() => { try { done.SetResult(work()); } catch (Exception ex) { done.SetException(ex); } });
        return done.Task;
    }
    public void Release(int index) => Pending[index]();
}

sealed class TestPdfAssets : IPdfAssets
{
    public PdfFontSet Fonts { get; }
    public byte[]? LogoJpeg { get; }
    public TestPdfAssets(string assetsDir)
    {
        Fonts = PdfFontSet.FromDirectory(Path.Combine(assetsDir, "Fonts"));
        string logo = Path.Combine(assetsDir, "mizan_logo.jpg");
        LogoJpeg = File.Exists(logo) ? File.ReadAllBytes(logo) : null;
    }
}

/// <summary>Everything a test needs: a real SQLite database in a temp folder, fake devices, and the services wired like the real program.</summary>
sealed class TestWorld : IDisposable
{
    public string Folder { get; }
    public AppPaths Paths { get; }
    public SqliteStore Store { get; }
    public FixedClock Clock { get; } = new();
    public FakeScaleLink Scale { get; } = new();
    public FakeDialogs Dialogs { get; } = new();
    public FakePrinter Printer { get; } = new();
    public FakeFiles Files { get; } = new();
    public FakeClipboard Clipboard { get; } = new();
    public FakeMachine Machine { get; } = new();
    public SwitchBackground Background { get; } = new();
    public MemoryLicenseStorage LicenseStorage { get; } = new();
    public AppServices Services { get; }
    public Core.Licensing.LicenseService License => Services.License;
    public AppSession Session { get; }

    // one signing key pair for all tests (the real private key never appears in the tests)
    static readonly byte[] SigningPrivate, SigningPublic;
    static TestWorld()
    {
        using var ec = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        SigningPrivate = ec.ExportPkcs8PrivateKey();
        SigningPublic = ec.ExportSubjectPublicKeyInfo();
    }

    /// <summary>An activation key for this test PC, signed with the test key pair.</summary>
    public string IssueKey(Core.Licensing.LicensePlan plan, int? days) =>
        Core.Licensing.LicenseKeyCodec.Issue(SigningPrivate, new Core.Licensing.LicenseKeyData(plan,
            Core.Licensing.MachineCode.From(Machine), Clock.Now.Date, days.HasValue ? Clock.Now.Date.AddDays(days.Value) : null, 1));

    public TestWorld(string assetsDir)
    {
        Folder = Path.Combine(Path.GetTempPath(), "awb_check_" + Guid.NewGuid().ToString("N"));
        Paths = new AppPaths(Folder);
        Paths.EnsureCreated();
        Store = SqliteStore.Open(Paths.DatabaseFile);
        Services = new AppServices
        {
            Auth = new Core.Services.AuthService(Store, Clock),
            Weighing = new Core.Services.WeighingService(Store, Clock, () => Services.License.IsUnlocked(Core.Licensing.PaidFeature.TruckFees)),
            Master = new Core.Services.MasterDataService(Store, Clock, () => Services.License.IsUnlocked(Core.Licensing.PaidFeature.TruckFees)),
            Activity = new Core.Services.ActivityService(Store, Clock),
            Clock = Clock, Paths = Paths, SettingsFile = new SettingsStore(Paths.SettingsFile),
            Scale = Scale, Dialogs = Dialogs, Printer = Printer, Files = Files, Ui = new ImmediateDispatcher(), Background = Background,
            Clipboard = Clipboard,
            License = new Core.Licensing.LicenseService(LicenseStorage, Machine, new Core.Licensing.LicenseKeyCodec(SigningPublic), Clock,
                () => Store.Run(s => s.Tickets.CountWeighed())),
            Pdf = new TestPdfAssets(assetsDir), BackupDatabase = Store.BackupTo
        };
        Session = new AppSession(Services);
    }

    /// <summary>First-run setup: the very first account is the Agent.</summary>
    public Core.Domain.UserAccount CreateAgent(string user = "agent", string pass = "secret1", int firstTicket = 1001) =>
        Agent = Services.Auth.CreateFirstAgent("Agent Person", user, pass, pass, firstTicket);

    /// <summary>An account as an older version of the program left it: a user (and no Agent) that exists before the update.</summary>
    public Core.Domain.UserAccount AddLegacyUser(string user, string pass, string role, string fullName = "Old User") =>
        Store.Run(s =>
        {
            int id = s.Users.Insert(new Core.Domain.UserAccount { Username = user, FullName = fullName, Role = role, IsActive = true },
                                    Core.Services.PasswordHasher.Hash(pass), DateTime.Now);
            return s.Users.GetById(id)!;
        });

    /// <summary>The Agent account of this test (made by CreateAgent / CreateAdmin).</summary>
    public Core.Domain.UserAccount Agent { get; private set; } = null!;

    /// <summary>Only the Agent can create a Super-Admin.</summary>
    public Core.Domain.UserAccount CreateSuperAdmin(Core.Domain.UserAccount agent, string user = "superadmin", string pass = "secret1") =>
        Services.Master.SaveUser(agent, new Core.Domain.UserAccount { Username = user, FullName = "Super Person", Role = Core.Domain.Roles.SuperAdmin }, pass, pass);

    /// <summary>
    /// An account with admin rights, made the way the program makes it: Agent -> Super-Admin -> Admin. Most checks only need
    /// "somebody who may manage things", so this builds the whole chain and returns the Admin.
    /// </summary>
    public Core.Domain.UserAccount CreateAdmin(string user = "admin", string pass = "secret1", int firstTicket = 1001)
    {
        var agent = CreateAgent("agent", pass, firstTicket);
        var superAdmin = CreateSuperAdmin(agent, "superadmin", pass);
        return Services.Master.SaveUser(superAdmin, new Core.Domain.UserAccount { Username = user, FullName = "Admin Person", Role = Core.Domain.Roles.Admin }, pass, pass);
    }

    public Core.Domain.UserAccount CreateOperator(Core.Domain.UserAccount admin, string user = "sara", string pass = "pass1234") =>
        Services.Master.SaveUser(admin, new Core.Domain.UserAccount { Username = user, FullName = "Sara Tesfaye", Role = Core.Domain.Roles.Operator }, pass, pass);

    public void Dispose()
    {
        try { Directory.Delete(Folder, true); } catch { }
    }
}

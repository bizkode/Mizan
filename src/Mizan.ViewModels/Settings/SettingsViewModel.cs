using System.Collections.ObjectModel;
using System.Globalization;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Licensing;
using Mizan.Core.Localization;
using Mizan.Core.Services;
using Mizan.Core.Settings;
using Mizan.ViewModels.Infrastructure;
using Mizan.ViewModels.Shell;

namespace Mizan.ViewModels.Settings;

/// <summary>
/// A COM port (or a printer) in a drop-down. The empty value means "choose automatically" / "Windows default printer"
/// and is shown in the current language.
/// </summary>
public sealed class PortItem : ObservableObject
{
    readonly string emptyKey;
    public string Value { get; }
    public PortItem(string value, string emptyTextKey = "settings.port_auto")
    {
        Value = value;
        emptyKey = emptyTextKey;
        Localizer.Instance.PropertyChanged += (_, e) => { if (e.PropertyName == "Item[]") OnPropertyChanged(nameof(Text)); };
    }
    public string Text => Value.Length == 0 ? Localizer.Instance.Get(emptyKey) : Value;
    public override string ToString() => Text;
}

/// <summary>
/// The Settings screen (administrators): COM port and line settings, how the weight is read, printing, language and theme,
/// the serial monitor and a database backup.
/// There is no Save button: every change is checked, saved and applied as soon as it is made. Drop-downs, check boxes and
/// presets apply at once; number boxes wait until typing has paused for about half a second (so "19200" is never applied
/// as "1", "19" or "192" on the way), and anything still waiting is applied when the user leaves the screen.
/// </summary>
public sealed class SettingsViewModel : ObservableObject
{
    /// <summary>Typing pause before a number box is applied: 6 ticks of the 100 ms live timer.</summary>
    const int TypingPauseTicks = 6;

    readonly AppSession session;
    bool loading;
    bool onScreen;
    int pendingTicks;

    PortItem selectedPort = new("");
    string baudText = "9600";
    int dataBits = 8;
    Choice<SerialParity> parity;
    Choice<SerialStopBits> stopBits;
    Choice<SerialFlowControl> flow;
    Choice<ModemLines> lines;

    string stableSamples = "3", holdSeconds = "1", signalSeconds = "3", tolerance = "0", debounce = "3";
    bool printKeyCaptures = true;

    Choice<PrintMode> printMode;
    PortItem selectedPrinter = new("", PrinterEmptyKey);
    const string PrinterEmptyKey = "settings.printer_default";
    Choice<AppLanguage> receiptLanguage;
    bool printAfterSave = true;

    Choice<AppLanguage> language;
    Choice<ThemeChoice> theme;

    public SettingsViewModel(AppSession session, LiveWeightViewModel live)
    {
        this.session = session;
        Live = live;

        ParityChoices = new[]
        {
            new Choice<SerialParity>(SerialParity.None, "parity.none"), new Choice<SerialParity>(SerialParity.Odd, "parity.odd"),
            new Choice<SerialParity>(SerialParity.Even, "parity.even"), new Choice<SerialParity>(SerialParity.Mark, "parity.mark"),
            new Choice<SerialParity>(SerialParity.Space, "parity.space")
        };
        StopBitChoices = new[]
        {
            new Choice<SerialStopBits>(SerialStopBits.One, "stop.one"), new Choice<SerialStopBits>(SerialStopBits.OnePointFive, "stop.one_half"),
            new Choice<SerialStopBits>(SerialStopBits.Two, "stop.two")
        };
        FlowChoices = new[]
        {
            new Choice<SerialFlowControl>(SerialFlowControl.None, "flow.none"), new Choice<SerialFlowControl>(SerialFlowControl.RtsCts, "flow.rts_cts"),
            new Choice<SerialFlowControl>(SerialFlowControl.DsrDtr, "flow.dsr_dtr"), new Choice<SerialFlowControl>(SerialFlowControl.XonXoff, "flow.xon_xoff")
        };
        LineChoices = new[]
        {
            new Choice<ModemLines>(ModemLines.Auto, "lines.auto"), new Choice<ModemLines>(ModemLines.DtrAndRts, "lines.dtr_rts"),
            new Choice<ModemLines>(ModemLines.DtrOnly, "lines.dtr"), new Choice<ModemLines>(ModemLines.RtsOnly, "lines.rts"),
            new Choice<ModemLines>(ModemLines.None, "lines.none")
        };
        PrintModeChoices = new[] { new Choice<PrintMode>(PrintMode.A4, "print.a4"), new Choice<PrintMode>(PrintMode.Receipt80mm, "print.pos") };
        // language names are always written in their own language, so a user can always find theirs
        LanguageChoices = new[] { new Choice<AppLanguage>(AppLanguage.English, "lang.english"), new Choice<AppLanguage>(AppLanguage.Amharic, "lang.amharic") };
        ThemeChoices = new[] { new Choice<ThemeChoice>(ThemeChoice.Light, "theme.light"), new Choice<ThemeChoice>(ThemeChoice.Dark, "theme.dark") };

        parity = ParityChoices[0]; stopBits = StopBitChoices[0]; flow = FlowChoices[0]; lines = LineChoices[0];
        printMode = PrintModeChoices[0]; receiptLanguage = LanguageChoices[0]; language = LanguageChoices[0]; theme = ThemeChoices[0];

        RescanCommand = new RelayCommand(() => { if (License.Allow(PaidFeature.SerialConfig)) session.Services.Scale.Rescan(); });
        DefaultsCommand = new RelayCommand(() => { if (License.Allow(PaidFeature.SerialConfig)) RestoreSerialDefaults(); });
        ClearMonitorCommand = new RelayCommand(Live.ClearMonitor);
        BackupCommand = new AsyncCommand(BackupAsync, () => session.Services.BackupDatabase != null);
        OpenDataFolderCommand = new RelayCommand(() => session.Services.Files.OpenFile(session.Services.Paths.Root));

        session.Services.Scale.PortsChanged += _ => session.Services.Ui.Post(RefreshPorts);
        // the serial monitor is a paid feature: it stops when the licence runs out and starts again when a key is entered
        session.License.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(Licensing.LicenseViewModel.IsUnlocked)) return;
            UpdateMonitor();
            if (onScreen) Load();      // the boxes show what is really saved, whichever way the licence changed
        };
        Live.MonitorLines.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsMonitorEmpty));
    }

    /// <summary>True while nothing was received yet (the monitor then shows a short hint).</summary>
    public bool IsMonitorEmpty => Live.MonitorLines.Count == 0;

    public LiveWeightViewModel Live { get; }
    public LocalizedMessage Message { get; } = new();
    /// <summary>The licence: status line, activation window, and the Agent's trial settings (shown in the Licence card).</summary>
    public Licensing.LicenseViewModel License => session.License;

    void UpdateMonitor() => Live.MonitorEnabled = onScreen && session.License.IsUnlocked;

    // ---------------------------------------------------------------- choices
    public ObservableCollection<PortItem> Ports { get; } = new();
    public ObservableCollection<PortItem> Printers { get; } = new();
    public IReadOnlyList<int> BaudRates => SerialSettings.CommonBaudRates;
    public IReadOnlyList<int> DataBitChoices => SerialSettings.DataBitChoices;
    public IReadOnlyList<Choice<SerialParity>> ParityChoices { get; }
    public IReadOnlyList<Choice<SerialStopBits>> StopBitChoices { get; }
    public IReadOnlyList<Choice<SerialFlowControl>> FlowChoices { get; }
    public IReadOnlyList<Choice<ModemLines>> LineChoices { get; }
    public IReadOnlyList<Choice<PrintMode>> PrintModeChoices { get; }
    public IReadOnlyList<Choice<AppLanguage>> LanguageChoices { get; }
    public IReadOnlyList<Choice<ThemeChoice>> ThemeChoices { get; }

    // ---------------------------------------------------------------- serial line
    public PortItem SelectedPort { get => selectedPort; set { if (value != null && SetProperty(ref selectedPort, value)) ChangedNow(); } }
    public string BaudText { get => baudText; set { if (SetProperty(ref baudText, value)) Typed(); } }
    public int DataBits { get => dataBits; set { if (SetProperty(ref dataBits, value)) ChangedNow(); } }
    public Choice<SerialParity> Parity { get => parity; set { if (SetProperty(ref parity, value)) ChangedNow(); } }
    public Choice<SerialStopBits> StopBits { get => stopBits; set { if (SetProperty(ref stopBits, value)) ChangedNow(); } }
    public Choice<SerialFlowControl> Flow { get => flow; set { if (SetProperty(ref flow, value)) ChangedNow(); } }
    public Choice<ModemLines> Lines { get => lines; set { if (SetProperty(ref lines, value)) ChangedNow(); } }

    // ---------------------------------------------------------------- reading
    public string StableSamples { get => stableSamples; set { if (SetProperty(ref stableSamples, value)) Typed(); } }
    public string HoldSeconds { get => holdSeconds; set { if (SetProperty(ref holdSeconds, value)) Typed(); } }
    public string SignalSeconds { get => signalSeconds; set { if (SetProperty(ref signalSeconds, value)) Typed(); } }
    public string Tolerance { get => tolerance; set { if (SetProperty(ref tolerance, value)) Typed(); } }
    public string Debounce { get => debounce; set { if (SetProperty(ref debounce, value)) Typed(); } }
    public bool PrintKeyCaptures { get => printKeyCaptures; set { if (SetProperty(ref printKeyCaptures, value)) ChangedNow(); } }

    // ---------------------------------------------------------------- printing
    public Choice<PrintMode> PrintModeChoice { get => printMode; set { if (SetProperty(ref printMode, value)) ChangedNow(); } }
    public PortItem SelectedPrinter
    {
        get => selectedPrinter;
        set
        {
            if (value == null || !SetProperty(ref selectedPrinter, value)) return;
            OnPropertyChanged(nameof(PrinterName));
            ChangedNow();
        }
    }

    /// <summary>"" = the Windows default printer.</summary>
    public string PrinterName
    {
        get => selectedPrinter.Value;
        set
        {
            string wanted = value ?? "";
            PortItem? match = Printers.FirstOrDefault(p => string.Equals(p.Value, wanted, StringComparison.OrdinalIgnoreCase));
            if (match == null) { match = new PortItem(wanted, PrinterEmptyKey); Printers.Add(match); }   // a saved printer that is not installed right now stays selectable
            SelectedPrinter = match;
        }
    }
    public Choice<AppLanguage> ReceiptLanguage { get => receiptLanguage; set { if (SetProperty(ref receiptLanguage, value)) ChangedNow(); } }
    public bool PrintAfterSave { get => printAfterSave; set { if (SetProperty(ref printAfterSave, value)) ChangedNow(); } }

    // ---------------------------------------------------------------- appearance (applied at once)
    public Choice<AppLanguage> Language
    {
        get => language;
        set { if (SetProperty(ref language, value) && !loading) session.SetLanguage(value.Value); }
    }

    public Choice<ThemeChoice> Theme
    {
        get => theme;
        set { if (SetProperty(ref theme, value) && !loading) session.SetTheme(value.Value); }
    }

    // ---------------------------------------------------------------- data
    public string DataFolder => session.Services.Paths.Root;
    public RelayCommand RescanCommand { get; }
    public RelayCommand DefaultsCommand { get; }
    public RelayCommand ClearMonitorCommand { get; }
    public AsyncCommand BackupCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }

    public bool IsActivePage
    {
        set
        {
            if (!value) { FlushPending(); License.FlushPending(); }   // leaving the screen: whatever was typed last is saved first
            onScreen = value;
            UpdateMonitor();
            if (value) { Load(); License.LoadTrialBoxes(); }
        }
    }

    // ---------------------------------------------------------------- saving as you go
    /// <summary>A drop-down, check box or preset changed: save and apply at once.</summary>
    void ChangedNow()
    {
        if (!loading) ApplyNow();
    }

    /// <summary>A number box changed: save and apply after the typing pause (see <see cref="Tick"/>).</summary>
    void Typed()
    {
        if (!loading) pendingTicks = TypingPauseTicks;
    }

    /// <summary>Called by the window's 100 ms timer. Applies the typed values once the user stopped typing.</summary>
    public void Tick()
    {
        if (pendingTicks > 0 && --pendingTicks == 0) ApplyNow();
    }

    /// <summary>Applies typed values that are still waiting (when the user leaves the box, the screen or signs out).</summary>
    public void FlushPending()
    {
        if (pendingTicks > 0) ApplyNow();
    }

    // ---------------------------------------------------------------- load
    public void Load()
    {
        pendingTicks = 0;
        loading = true;
        try
        {
            AppSettings s = session.Settings;
            RefreshPorts();
            RefreshPrinters();

            SerialSettings c = s.Serial;
            SelectedPort = Ports.FirstOrDefault(p => string.Equals(p.Value, c.PortName, StringComparison.OrdinalIgnoreCase)) ?? AddPort(c.PortName);
            BaudText = c.BaudRate.ToString(CultureInfo.InvariantCulture);
            DataBits = c.DataBits;
            Parity = ParityChoices.First(x => x.Value == c.Parity);
            StopBits = StopBitChoices.First(x => x.Value == c.StopBits);
            Flow = FlowChoices.First(x => x.Value == c.FlowControl);
            Lines = LineChoices.First(x => x.Value == c.Lines);

            ScaleReadingSettings r = s.Reading;
            StableSamples = r.StableSamples.ToString(CultureInfo.InvariantCulture);
            HoldSeconds = r.StableHoldSeconds.ToString("0.##", CultureInfo.InvariantCulture);
            SignalSeconds = r.SignalTimeoutSeconds.ToString("0.##", CultureInfo.InvariantCulture);
            Tolerance = r.ToleranceKg.ToString("0.###", CultureInfo.InvariantCulture);
            Debounce = r.PrintKeyDebounceSeconds.ToString("0.##", CultureInfo.InvariantCulture);
            PrintKeyCaptures = r.PrintKeyCaptures;

            PrintModeChoice = PrintModeChoices.First(x => x.Value == s.PrintMode);
            PrinterName = s.PrinterName;
            ReceiptLanguage = LanguageChoices.First(x => x.Value == s.ReceiptLanguage);
            PrintAfterSave = s.PrintAfterSave;
            Language = LanguageChoices.First(x => x.Value == s.Language);
            Theme = ThemeChoices.First(x => x.Value == s.Theme);
            Message.Clear();
        }
        finally { loading = false; }
    }

    PortItem AddPort(string name)
    {
        var item = new PortItem(name);
        Ports.Add(item);
        return item;
    }

    void RefreshPorts()
    {
        string keep = selectedPort.Value;
        var names = session.Services.Scale.Ports;
        Ports.Clear();
        Ports.Add(new PortItem(""));
        foreach (string n in names) Ports.Add(new PortItem(n));
        // a port chosen earlier that is currently unplugged stays visible so the setting is not lost silently
        PortItem? same = Ports.FirstOrDefault(p => string.Equals(p.Value, keep, StringComparison.OrdinalIgnoreCase));
        selectedPort = same ?? AddPort(keep);
        OnPropertyChanged(nameof(SelectedPort));
    }

    void RefreshPrinters()
    {
        string keep = PrinterName;
        Printers.Clear();
        Printers.Add(new PortItem("", PrinterEmptyKey));   // the Windows default printer
        foreach (string p in session.Services.Printer.GetPrinterNames()) Printers.Add(new PortItem(p, PrinterEmptyKey));
        PrinterName = keep;
    }

    /// <summary>
    /// Checks every value of the screen, saves them and applies them to the scale link. A wrong number shows its message and
    /// nothing is saved until it is corrected. The port is reopened only when a line setting really changed.
    /// </summary>
    void ApplyNow()
    {
        pendingTicks = 0;
        try
        {
            if (session.CurrentUser?.IsAdmin != true) throw new BusinessRuleException("err.admin_required");
            AppSettings s = session.Settings.Clone();

            // Serial and reading settings are a paid feature: while locked, whatever the boxes show is NOT saved
            // (the screen greys them out as well; this is the second line of defence).
            if (session.Services.License.IsUnlocked(PaidFeature.SerialConfig))
            {
                if (!int.TryParse(baudText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int baud) || baud < 110 || baud > 3_000_000)
                { Message.Error("settings.baud_invalid"); return; }
                if (!int.TryParse(stableSamples.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int samples) || samples < 1 || samples > 50)
                { Message.Error("settings.samples_invalid"); return; }
                if (!TryNumber(holdSeconds, 0, 30, out double hold) || !TryNumber(signalSeconds, 0.5, 60, out double signal)
                    || !TryNumber(tolerance, 0, 1000, out double tol) || !TryNumber(debounce, 0, 60, out double deb))
                { Message.Error("settings.number_invalid"); return; }

                s.Serial = new SerialSettings
                {
                    PortName = selectedPort.Value, BaudRate = baud, DataBits = dataBits, Parity = parity.Value,
                    StopBits = stopBits.Value, FlowControl = flow.Value, Lines = lines.Value
                }.Normalize();
                s.Reading = new ScaleReadingSettings
                {
                    StableSamples = samples, StableHoldSeconds = hold, SignalTimeoutSeconds = signal, ToleranceKg = tol,
                    PrintKeyCaptures = printKeyCaptures, PrintKeyDebounceSeconds = deb
                }.Normalize();
            }
            s.PrintMode = printMode.Value;
            s.PrinterName = PrinterName;
            s.ReceiptLanguage = receiptLanguage.Value;
            s.PrintAfterSave = printAfterSave;

            string[] changed = ChangedGroups(session.Settings, s);
            session.SaveSettings(s);
            // the activity log notes which groups of settings an administrator changed (not the values: those can hold a port or printer name)
            if (changed.Length > 0) session.Services.Activity.Record(session.CurrentUser, ActivityActions.SettingsChanged, null, changed);
            ShowNormalizedChoices();
            Message.Success("settings.saved");
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    /// <summary>
    /// The driver only accepts some data-bit / stop-bit pairs, so saving may have corrected one of them (5 data bits with 2 stop
    /// bits becomes 1.5, and so on). Show the corrected drop-downs. Number boxes are never rewritten while someone may be typing.
    /// </summary>
    void ShowNormalizedChoices()
    {
        SerialSettings saved = session.Settings.Serial;
        if (saved.DataBits == dataBits && saved.StopBits == stopBits.Value) return;
        // posted, so the drop-down that was just changed has finished updating before it is changed again
        session.Services.Ui.Post(() =>
        {
            bool was = loading;
            loading = true;
            try
            {
                DataBits = saved.DataBits;
                StopBits = StopBitChoices.First(x => x.Value == saved.StopBits);
            }
            finally { loading = was; }
        });
    }

    static bool TryNumber(string text, double min, double max, out double value) =>
        double.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;

    void RestoreSerialDefaults()
    {
        var d = new SerialSettings();
        loading = true;   // set every value first, then save once
        try
        {
            SelectedPort = Ports.First(p => p.Value.Length == 0);
            BaudText = d.BaudRate.ToString(CultureInfo.InvariantCulture);
            DataBits = d.DataBits;
            Parity = ParityChoices.First(x => x.Value == d.Parity);
            StopBits = StopBitChoices.First(x => x.Value == d.StopBits);
            Flow = FlowChoices.First(x => x.Value == d.FlowControl);
            Lines = LineChoices.First(x => x.Value == d.Lines);
        }
        finally { loading = false; }
        ApplyNow();
        if (!Message.IsError) Message.Success("settings.defaults_loaded");
    }

    /// <summary>Which groups of settings differ between two copies, as codes for the activity log ("serial_port", "printing").</summary>
    static string[] ChangedGroups(AppSettings before, AppSettings after)
    {
        var codes = new List<string>();
        if (Json(before.Serial) != Json(after.Serial) || Json(before.Reading) != Json(after.Reading)) codes.Add(FieldCodes.SerialPort);
        if (before.PrintMode != after.PrintMode || before.PrinterName != after.PrinterName ||
            before.ReceiptLanguage != after.ReceiptLanguage || before.PrintAfterSave != after.PrintAfterSave) codes.Add(FieldCodes.Printing);
        return codes.ToArray();
    }

    static string Json<T>(T value) => System.Text.Json.JsonSerializer.Serialize(value);

    async Task BackupAsync()
    {
        if (!session.License.Allow(PaidFeature.Backup)) return;
        var svc = session.Services;
        try
        {
            string stamp = TimeFormat.FileStamp(svc.Clock.Now);
            string? path = await svc.Dialogs.PickSaveFileAsync(Localizer.Instance.Get("settings.backup_title"), "weighbridge_backup_" + stamp, "db", "SQLite");
            if (path == null) return;
            await Task.Run(() => svc.BackupDatabase!(path));
            svc.Activity.Record(session.CurrentUser, ActivityActions.BackupMade);
            Message.Success("settings.backup_done", path);
        }
        catch (Exception ex) { Message.Error(ex); }
    }
}

using System.Globalization;
using System.Security.Cryptography;
using System.Windows.Input;
using Mizan.Core.Common;
using Mizan.Core.Licensing;

namespace Mizan.KeyTool.ViewModels;

/// <summary>
/// Everything the key maker window shows and does, with no Avalonia in it (so it is tested like the rest of the program).
///
/// The window has a setup card on top (where things stand, and the button that fixes the next thing) and three tabs:
/// Make key / Keys sold / Check a key. The seller's normal day is: paste the machine code, pick the plan, press Make key,
/// paste the copied message to the customer.
/// </summary>
public sealed class KeyMakerViewModel : ObservableBase
{
    readonly IKeyMakerHost host;
    readonly KeyMakerSettings settings;
    readonly string? settingsPath;
    readonly IClock? clock;
    readonly string?[] searchFrom;

    KeyMaker maker;
    SetupCheck setup;
    FoundKeys? found;

    string notice = "";
    bool noticeIsError;
    int tabIndex;

    string machineText = "", daysText = "", customer = "";
    LicensePlan plan = LicensePlan.Monthly;
    bool autoCopy = true;
    IssuedKey? result;

    string historyFilter = "";
    List<HistoryRow> allRows = new();
    IReadOnlyList<HistoryRow> rows = Array.Empty<HistoryRow>();

    string checkText = "";
    KeyCheck? check;

    /// <param name="settingsPath">Where the settings file is (null = the normal place in AppData).</param>
    /// <param name="searchFrom">Folders to look for the program's LicenseKeys.cs from (the tool's own folder, the current folder).</param>
    public KeyMakerViewModel(IKeyMakerHost host, KeyMakerSettings settings, string? settingsPath = null, IClock? clock = null, params string?[] searchFrom)
    {
        this.host = host;
        this.settings = settings;
        this.settingsPath = settingsPath;
        this.clock = clock;
        this.searchFrom = searchFrom;

        (string folder, string? program) = settings.Resolve(searchFrom);
        maker = new KeyMaker(folder, program, clock);
        setup = maker.CheckSetup();
        found = LookForEarlierKeys();

        SetupNowCommand = new ActionCommand(() => Run(SetupNow), () => ShowSetupNow);
        UseFoundKeysCommand = new ActionCommand(() => Run(UseFoundKeys), () => HasFoundKeys);
        FixProgramCommand = new ActionCommand(() => Run(FixProgram), () => NeedsProgramFix);
        ChooseKeyFolderCommand = new TaskCommand(ChooseKeyFolderAsync);
        ChooseProgramFolderCommand = new TaskCommand(ChooseProgramFolderAsync);
        BackupCommand = new TaskCommand(BackupAsync, () => maker.HasKeys);
        OpenKeyFolderCommand = new ActionCommand(OpenKeyFolder);
        RefreshCommand = new ActionCommand(() => { Refresh(); Ok("Checked again."); });

        MakeKeyCommand = new TaskCommand(MakeKeyAsync, () => CanMake);
        PasteMachineCommand = new TaskCommand(PasteMachineAsync);
        CopyKeyCommand = new TaskCommand(() => CopyAsync(result?.Key, "Key copied."), () => HasResult);
        CopyMessageCommand = new TaskCommand(() => CopyAsync(result?.Message(), "Message copied - paste it to the customer."), () => HasResult);

        PasteKeyCommand = new TaskCommand(PasteKeyAsync);
        CopyRowKeyCommand = new TaskCommand(p => p is HistoryRow r ? CopyAsync(r.Key, "Key " + r.Serial + " copied.") : Task.CompletedTask);
        RenewCommand = new ActionCommand(p => { if (p is HistoryRow r) Renew(r); });

        ReloadHistory();
    }

    // ------------------------------------------------------------------ setup card

    public string KeyFolder => maker.KeyFolder;
    public string ProgramFile => maker.ProgramKeyFile ?? "not chosen yet";
    public string SetupHeadline => HasFoundKeys ? "Keys from an earlier setup were found" : setup.Headline;
    public string SetupDetail => HasFoundKeys ? FoundKeysText : setup.Detail;
    public bool NeedsSetup => setup.NeedsSetup;
    /// <summary>Set up now is offered only when no earlier keys exist: making a new pair would stop every key already made.</summary>
    public bool ShowSetupNow => setup.NeedsSetup && !HasFoundKeys;
    /// <summary>Private keys from an earlier setup (e.g. the old command-line tool) exist elsewhere and this key folder has none.</summary>
    public bool HasFoundKeys => found != null && !maker.HasKeys;
    public string FoundKeysText
    {
        get
        {
            if (found == null) return "";
            string text = "They are in " + found.Folder + (maker.ProgramKeyFile == null ? "" : found.MatchesProgram ? " and are the keys your program trusts" : " but do not match the key in your program") +
                          (found.KeysIssued > 0 ? "; " + found.KeysIssued + (found.KeysIssued == 1 ? " key was" : " keys were") + " made with them" : "") + ". ";
            return text + "Press Copy found keys to keep using them from your safe key folder (that place can be erased by a Clean or rebuild). Making new keys instead would stop every key you already made from working.";
        }
    }
    public bool NeedsProgramFix => setup.NeedsProgramFix;
    public bool NeedsProgramChoice => setup.State == SetupState.ProgramNotFound;
    public bool IsReady => setup.IsReady;
    /// <summary>The headline is green when ready, orange when something needs doing.</summary>
    public bool NeedsAttention => !setup.IsReady;
    public bool CanMakeKeys => setup.CanIssue;
    public bool HasKeys => maker.HasKeys;

    public ICommand SetupNowCommand { get; }
    public ICommand UseFoundKeysCommand { get; }
    public ICommand FixProgramCommand { get; }
    public ICommand ChooseKeyFolderCommand { get; }
    public ICommand ChooseProgramFolderCommand { get; }
    public ICommand BackupCommand { get; }
    public ICommand OpenKeyFolderCommand { get; }
    public ICommand RefreshCommand { get; }

    /// <summary>One line under the card after something was done (green) or failed (red).</summary>
    public string Notice { get => notice; private set { if (SetProperty(ref notice, value)) Raise(nameof(HasNotice)); } }
    public bool NoticeIsError { get => noticeIsError; private set => SetProperty(ref noticeIsError, value); }
    public bool HasNotice => notice.Length > 0;

    /// <summary>0 = Make key, 1 = Keys sold, 2 = Check a key.</summary>
    public int TabIndex { get => tabIndex; set => SetProperty(ref tabIndex, value); }

    void SetupNow()
    {
        if (HasFoundKeys)
            throw new KeyToolException("Keys from an earlier setup exist in " + found!.Folder + ". Press Copy found keys to keep using them - making new keys would stop every key you already made from working. (To really start over, move that folder away first.)");
        PairResult made = maker.CreatePair();
        settings.KeyFolder = maker.KeyFolder;
        settings.ProgramKeyFile = maker.ProgramKeyFile;
        settings.Save(settingsPath);
        Refresh();
        Ok(made.AppliedToProgram
            ? "Done. Your keys are in " + maker.KeyFolder + ". The public key is now in LicenseKeys.cs - rebuild the program and the installer. Then press Back up keys."
            : "Your keys are made in " + maker.KeyFolder + ", but the program folder is not chosen, so LicenseKeys.cs was not changed. Choose the program folder, then press Fix program.");
    }

    void UseFoundKeys()
    {
        FoundKeys from = found ?? throw new KeyToolException("No earlier keys were found.");
        maker.AdoptKeys(from.Folder);
        settings.KeyFolder = maker.KeyFolder;
        settings.ProgramKeyFile = maker.ProgramKeyFile;
        settings.Save(settingsPath);
        Refresh();
        Ok("Copied your earlier keys from " + from.Folder + " into " + maker.KeyFolder + (from.KeysIssued > 0 ? " together with the list of " + from.KeysIssued + " keys already made" : "") +
           ". The old copy was left where it was - delete it only after you have pressed Back up keys." + (NeedsProgramFix ? " The program does not trust these keys yet - press Fix program." : ""));
    }

    FoundKeys? LookForEarlierKeys() => maker.HasKeys ? null : maker.FindExistingKeys(searchFrom).FirstOrDefault();

    void FixProgram()
    {
        maker.ApplyToProgram();
        Refresh();
        Ok("Done. LicenseKeys.cs now holds your public key - rebuild the program and the installer.");
    }

    async Task ChooseKeyFolderAsync()
    {
        string? picked = await host.PickFolderAsync("Choose the folder that holds (or will hold) your keys", maker.KeyFolder);
        if (picked == null) return;
        Run(() =>
        {
            UseFolders(picked, maker.ProgramKeyFile);
            Ok(maker.HasKeys ? "Using the keys found in " + maker.KeyFolder + "." : "No keys in that folder yet. Press Set up now to make them there.");
        });
    }

    async Task ChooseProgramFolderAsync()
    {
        string? picked = await host.PickFolderAsync("Choose the program folder (the one that contains src)", maker.ProgramKeyFile == null ? null : Path.GetDirectoryName(maker.ProgramKeyFile));
        if (picked == null) return;
        string? file = KeyMaker.ProgramKeyFileIn(picked);
        if (file == null) { Fail("LicenseKeys.cs was not found in " + picked + ". Choose the folder that contains the src folder."); return; }
        Run(() =>
        {
            UseFolders(maker.KeyFolder, file);
            Ok(NeedsProgramFix ? "Program found. It does not trust your keys yet - press Fix program." : "Program found: " + file);
        });
    }

    async Task BackupAsync()
    {
        string? picked = await host.PickFolderAsync("Choose where to keep the backup (a USB drive is best)", null);
        if (picked == null) return;
        Run(() => Ok("Backed up to " + maker.BackupTo(picked) + ". Keep that copy somewhere safe and private."));
    }

    void OpenKeyFolder()
    {
        if (Directory.Exists(maker.KeyFolder)) host.OpenFolder(maker.KeyFolder);
        else Fail("The key folder does not exist yet. Press Set up now to make it.");
    }

    void UseFolders(string keyFolder, string? programFile)
    {
        maker = new KeyMaker(keyFolder, programFile, clock);
        settings.KeyFolder = maker.KeyFolder;
        settings.ProgramKeyFile = maker.ProgramKeyFile;
        settings.Save(settingsPath);
        Refresh();
    }

    /// <summary>Reads the situation again (after a setup, a folder change, or when the seller asks).</summary>
    void Refresh()
    {
        setup = maker.CheckSetup();
        found = LookForEarlierKeys();
        ReloadHistory();
        RecheckKey();
        RaiseAll(nameof(KeyFolder), nameof(ProgramFile), nameof(SetupHeadline), nameof(SetupDetail), nameof(NeedsSetup), nameof(ShowSetupNow), nameof(HasFoundKeys), nameof(NeedsProgramFix),
                 nameof(NeedsProgramChoice), nameof(IsReady), nameof(NeedsAttention), nameof(CanMakeKeys), nameof(HasKeys), nameof(CanMake));
        ((ActionCommand)SetupNowCommand).RaiseCanExecuteChanged();
        ((ActionCommand)UseFoundKeysCommand).RaiseCanExecuteChanged();
        ((ActionCommand)FixProgramCommand).RaiseCanExecuteChanged();
        ((TaskCommand)BackupCommand).RaiseCanExecuteChanged();
        ((TaskCommand)MakeKeyCommand).RaiseCanExecuteChanged();
    }

    // ------------------------------------------------------------------ make key

    public string MachineText
    {
        get => machineText;
        set
        {
            if (!SetProperty(ref machineText, value ?? "")) return;
            RaiseAll(nameof(MachineStatus), nameof(MachineOk), nameof(MachineBad), nameof(CanMake));
            ((TaskCommand)MakeKeyCommand).RaiseCanExecuteChanged();
        }
    }

    /// <summary>Tells the seller at once whether what they pasted is a machine code (a whole e-mail may be pasted: the code is found in it).</summary>
    public string MachineStatus => machineText.Trim().Length == 0 ? "" : FoundMachine is { } code ? "Machine code: " + code : "Not a machine code yet - it looks like XXXXX-XXXXX.";
    public bool MachineOk => FoundMachine != null;
    public bool MachineBad => machineText.Trim().Length > 0 && FoundMachine == null;
    string? FoundMachine => KeyMaker.FindMachineCode(machineText);

    public bool IsMonthly { get => plan == LicensePlan.Monthly; set { if (value) Plan = LicensePlan.Monthly; } }
    public bool IsAnnual { get => plan == LicensePlan.Annual; set { if (value) Plan = LicensePlan.Annual; } }
    public bool IsLifetime { get => plan == LicensePlan.Lifetime; set { if (value) Plan = LicensePlan.Lifetime; } }

    LicensePlan Plan
    {
        get => plan;
        set
        {
            if (!SetProperty(ref plan, value)) return;
            RaiseAll(nameof(IsMonthly), nameof(IsAnnual), nameof(IsLifetime), nameof(DaysVisible), nameof(DaysHint), nameof(EndsPreview));
        }
    }

    /// <summary>The number of days (empty = the plan's usual length). Lifetime keys have no days.</summary>
    public string DaysText
    {
        get => daysText;
        set { if (SetProperty(ref daysText, value ?? "")) Raise(nameof(EndsPreview)); }
    }

    public bool DaysVisible => plan != LicensePlan.Lifetime;
    public string DaysHint => "Days the key works, counted from today. Empty = " + KeyMaker.DefaultDays(plan) + ".";

    /// <summary>"Works until 03/01/2027" - what the key will say, before it is made.</summary>
    public string EndsPreview
    {
        get
        {
            if (plan == LicensePlan.Lifetime) return "Never ends";
            if (!TryDays(out int? days, out string? error)) return error!;
            return "Works until " + TimeFormat.Date(maker.Today.AddDays(days ?? KeyMaker.DefaultDays(plan)));
        }
    }

    public string Customer { get => customer; set => SetProperty(ref customer, value ?? ""); }

    /// <summary>Copy the message for the customer to the clipboard as soon as the key is made.</summary>
    public bool AutoCopy { get => autoCopy; set => SetProperty(ref autoCopy, value); }

    public bool CanMake => setup.CanIssue && MachineOk;

    public ICommand MakeKeyCommand { get; }
    public ICommand PasteMachineCommand { get; }
    public ICommand CopyKeyCommand { get; }
    public ICommand CopyMessageCommand { get; }

    public bool HasResult => result != null;
    public string ResultKey => result?.Key ?? "";
    public string ResultSummary => result == null ? "" :
        result.Data.Plan + " for " + result.Data.MachineCode + " - " +
        (result.Data.ExpiresOn.HasValue ? "works until " + TimeFormat.Date(result.Data.ExpiresOn.Value) : "never ends") + " - serial " + result.Data.Serial;

    bool TryDays(out int? days, out string? error)
    {
        days = null;
        error = null;
        string text = daysText.Trim();
        if (text.Length == 0 || plan == LicensePlan.Lifetime) return true;
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1 || n > 3660)
        {
            error = "Days must be a number from 1 to 3660.";
            return false;
        }
        days = n;
        return true;
    }

    async Task MakeKeyAsync()
    {
        if (!TryDays(out int? days, out string? error)) { Fail(error!); return; }

        IssuedKey made;
        try { made = maker.Issue(plan, machineText, days, customer); }
        catch (Exception ex) when (IsReportable(ex)) { Fail(ex.Message); return; }

        result = made;
        MachineText = "";
        Customer = "";
        DaysText = "";
        ReloadHistory();
        RaiseAll(nameof(HasResult), nameof(ResultKey), nameof(ResultSummary));
        ((TaskCommand)CopyKeyCommand).RaiseCanExecuteChanged();
        ((TaskCommand)CopyMessageCommand).RaiseCanExecuteChanged();

        string text = "Key made for " + made.Data.MachineCode + " (serial " + made.Data.Serial + ") and saved in the list of keys sold.";
        if (autoCopy)
        {
            try { await host.CopyTextAsync(made.Message()); text += " The message for the customer is copied - paste it into your e-mail or chat."; }
            catch (Exception ex) when (IsReportable(ex)) { text += " Copying failed - press Copy message."; }
        }
        if (NeedsProgramFix) text += " Careful: the program does not trust your keys yet (see above).";
        Ok(text);
    }

    async Task PasteMachineAsync()
    {
        string? text = await ReadClipboard();
        if (text == null) return;
        MachineText = KeyMaker.FindMachineCode(text) ?? text.Trim();
        Notice = "";
    }

    // ------------------------------------------------------------------ keys sold

    public IReadOnlyList<HistoryRow> Rows { get => rows; private set => SetProperty(ref rows, value); }
    public ICommand CopyRowKeyCommand { get; }
    public ICommand RenewCommand { get; }

    public string HistoryFilter
    {
        get => historyFilter;
        set { if (SetProperty(ref historyFilter, value ?? "")) ApplyHistoryFilter(); }
    }

    public bool HasHistory => allRows.Count > 0;
    public bool NoHistory => allRows.Count == 0;
    public string HistoryCount => allRows.Count == 0 ? "No keys made yet" :
        rows.Count == allRows.Count ? allRows.Count + (allRows.Count == 1 ? " key" : " keys") : rows.Count + " of " + allRows.Count + " keys";

    void ReloadHistory()
    {
        DateTime today = maker.Today;
        allRows = maker.History().Select(r => new HistoryRow(r, today, CopyRowKeyCommand, RenewCommand)).ToList();
        ApplyHistoryFilter();
    }

    void ApplyHistoryFilter()
    {
        Rows = allRows.Where(r => r.Matches(historyFilter)).ToList();
        RaiseAll(nameof(HasHistory), nameof(NoHistory), nameof(HistoryCount));
    }

    /// <summary>Fills the Make key tab with an earlier sale's computer and customer (the customer renews: same computer, new key).</summary>
    void Renew(HistoryRow row)
    {
        if (Enum.TryParse(row.Record.Plan, out LicensePlan renewed)) Plan = renewed;
        MachineText = row.Machine;
        Customer = row.Record.Customer;
        DaysText = "";
        TabIndex = 0;
        Ok("Renewal for " + row.Machine + " filled in - check the plan and press Make key.");
    }

    // ------------------------------------------------------------------ check a key

    public string CheckText
    {
        get => checkText;
        set { if (SetProperty(ref checkText, value ?? "")) RecheckKey(); }
    }

    public ICommand PasteKeyCommand { get; }
    public bool HasCheck => check != null && checkText.Trim().Length > 0;
    public bool CheckIsValid => HasCheck && check!.IsValid;
    public bool CheckIsInvalid => HasCheck && !check!.IsValid;
    public string CheckHeadline => HasCheck ? check!.Headline : "";
    public string CheckBody => HasCheck ? string.Join(Environment.NewLine, check!.Lines) : "";

    void RecheckKey()
    {
        check = checkText.Trim().Length == 0 ? null : maker.Check(checkText);
        RaiseAll(nameof(HasCheck), nameof(CheckIsValid), nameof(CheckIsInvalid), nameof(CheckHeadline), nameof(CheckBody));
    }

    async Task PasteKeyAsync()
    {
        string? text = await ReadClipboard();
        if (text != null) CheckText = text.Trim();
    }

    // ------------------------------------------------------------------ helpers

    async Task CopyAsync(string? text, string done)
    {
        if (string.IsNullOrEmpty(text)) return;
        try { await host.CopyTextAsync(text); Ok(done); }
        catch (Exception ex) when (IsReportable(ex)) { Fail("Could not copy: " + ex.Message); }
    }

    async Task<string?> ReadClipboard()
    {
        try
        {
            string? text = await host.ReadClipboardTextAsync();
            if (string.IsNullOrWhiteSpace(text)) { Fail("The clipboard has no text."); return null; }
            return text;
        }
        catch (Exception ex) when (IsReportable(ex)) { Fail("Could not read the clipboard: " + ex.Message); return null; }
    }

    /// <summary>Runs something that can fail in a way the seller can fix, and shows the reason instead of crashing the window.</summary>
    void Run(Action action)
    {
        try { action(); }
        catch (Exception ex) when (IsReportable(ex)) { Fail(ex.Message); }
    }

    static bool IsReportable(Exception ex) =>
        ex is KeyToolException or IOException or UnauthorizedAccessException or CryptographicException or FormatException or InvalidOperationException;

    void Ok(string text) { NoticeIsError = false; Notice = text; }
    void Fail(string text) { NoticeIsError = true; Notice = text; }
}

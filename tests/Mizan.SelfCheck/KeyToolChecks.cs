using System.Security.Cryptography;
using Mizan.Core.Common;
using Mizan.Core.Licensing;
using Mizan.KeyTool;
using Mizan.KeyTool.ViewModels;

namespace Mizan.SelfCheck;

/// <summary>The seller's key maker: setup, making and checking keys, the list of keys sold, and the window's view-model.</summary>
static class KeyToolChecks
{
    /// <summary>A throw-away key folder and a throw-away copy of the program's LicenseKeys.cs.</summary>
    sealed class Rig : IDisposable
    {
        public readonly string Root = Path.Combine(Path.GetTempPath(), "awb_keytool_" + Guid.NewGuid().ToString("N"));
        public readonly string Keys, Repo, ProgramFile;
        public readonly FixedClock Clock = new();

        public Rig(string realRoot)
        {
            Keys = Path.Combine(Root, "keys");
            Repo = Path.Combine(Root, "repo");
            ProgramFile = Path.Combine(Repo, KeyMaker.ProgramKeyRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(ProgramFile)!);
            File.Copy(Path.Combine(realRoot, KeyMaker.ProgramKeyRelativePath), ProgramFile);
        }

        public KeyMaker Maker(bool withProgram = true) => new(Keys, withProgram ? ProgramFile : null, Clock);
        public string ProgramText => File.ReadAllText(ProgramFile);

        public void Dispose() { try { Directory.Delete(Root, true); } catch (IOException) { } }
    }

    /// <summary>The window's services, answered at once: folders to pick, the clipboard, what was copied.</summary>
    sealed class FakeHost : IKeyMakerHost
    {
        public readonly Queue<string?> Folders = new();
        public string? Clipboard;
        public readonly List<string> Copied = new();
        public readonly List<string> Opened = new();
        public bool ClipboardFails;

        public Task<string?> PickFolderAsync(string title, string? startFolder) => Task.FromResult(Folders.Count > 0 ? Folders.Dequeue() : null);
        public Task CopyTextAsync(string text)
        {
            if (ClipboardFails) throw new IOException("clipboard busy");
            Copied.Add(text);
            Clipboard = text;
            return Task.CompletedTask;
        }
        public Task<string?> ReadClipboardTextAsync() => Task.FromResult(Clipboard);
        public void OpenFolder(string path) => Opened.Add(path);
    }

    const string Machine = "ABCDE-FGHJG";

    public static void Run(string root)
    {
        Check.Section("Key maker: setup, keys, list of keys sold");

        Check.Run("setup makes the key pair and writes the public key into LicenseKeys.cs; before that it says 'not set up'", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            SetupCheck before = maker.CheckSetup();
            Assert.Equal(SetupState.NoKeys, before.State);
            Assert.True(before.NeedsSetup && !before.CanIssue, "nothing can be issued before the setup");

            PairResult made = maker.CreatePair();
            Assert.True(File.Exists(made.PrivatePath) && File.Exists(made.PublicPath));
            Assert.True(made.AppliedToProgram);
            Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(rig.ProgramText, "FromBase64String").Count);
            Assert.Same(maker.PublicKeyOfPrivate(), maker.ReadProgramKey());
            Assert.Same(maker.PublicKeyOfPrivate(), KeyMaker.ReadPublicFile(made.PublicPath));
            Assert.Equal(SetupState.Ready, maker.CheckSetup().State);
            Assert.True(maker.CheckSetup().IsReady && maker.CheckSetup().CanIssue);
        });

        Check.Run("setup never overwrites an existing private key and never touches a file that is not LicenseKeys.cs", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            maker.CreatePair();
            string privateBefore = File.ReadAllText(maker.PrivatePath), programBefore = rig.ProgramText;
            Assert.Throws("already exists", () => maker.CreatePair());
            Assert.Equal(privateBefore, File.ReadAllText(maker.PrivatePath));
            Assert.Equal(programBefore, rig.ProgramText);

            string other = Path.Combine(rig.Root, "other.cs");
            File.WriteAllText(other, "class NotTheKeyFile { }");
            var wrong = new KeyMaker(Path.Combine(rig.Root, "keys2"), other, rig.Clock);
            Assert.Throws("does not look like LicenseKeys.cs", () => wrong.CreatePair());
            Assert.False(wrong.HasKeys, "a wrong program file must not leave a half-done setup behind");
            Assert.Equal("class NotTheKeyFile { }", File.ReadAllText(other));
        });

        Check.Run("a program that holds another key is detected, can still issue, and is fixed in one step", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            maker.CreatePair(applyToProgram: false);
            SetupCheck check = maker.CheckSetup();
            Assert.Equal(SetupState.ProgramMismatch, check.State);
            Assert.True(check.NeedsProgramFix && check.CanIssue, "keys can be made, with a warning");

            maker.ApplyToProgram();
            Assert.Equal(SetupState.Ready, maker.CheckSetup().State);
            Assert.Same(maker.PublicKeyOfPrivate(), maker.ReadProgramKey());

            Assert.Equal(SetupState.ProgramNotFound, rig.Maker(withProgram: false).CheckSetup().State);
            Assert.Throws("not chosen", () => rig.Maker(withProgram: false).ApplyToProgram());
        });

        Check.Run("a damaged private key is reported, not thrown", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            maker.CreatePair();
            File.WriteAllText(maker.PrivatePath, "this is not a key");
            SetupCheck check = maker.CheckSetup();
            Assert.Equal(SetupState.KeysUnreadable, check.State);
            Assert.True(check.NeedsSetup && !check.CanIssue);
        });

        Check.Run("issue: the key reads back with plan, machine, dates and serial; monthly 31 days, annual 366, custom days, lifetime never", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            maker.CreatePair();
            var codec = new LicenseKeyCodec(maker.PublicKeyOfPrivate());
            DateTime today = rig.Clock.Now.Date;

            IssuedKey monthly = maker.Issue(LicensePlan.Monthly, Machine);
            LicenseKeyData m = codec.TryRead(monthly.Key)!;
            Assert.Equal(LicensePlan.Monthly, m.Plan);
            Assert.Equal(Machine, m.MachineCode);
            Assert.Equal(today, m.IssuedOn);
            Assert.Equal(today.AddDays(31), m.ExpiresOn!.Value);
            Assert.Equal(1u, m.Serial);

            LicenseKeyData a = codec.TryRead(maker.Issue(LicensePlan.Annual, Machine).Key)!;
            Assert.Equal(today.AddDays(366), a.ExpiresOn!.Value);
            Assert.Equal(2u, a.Serial);

            LicenseKeyData custom = codec.TryRead(maker.Issue(LicensePlan.Monthly, Machine, 45).Key)!;
            Assert.Equal(today.AddDays(45), custom.ExpiresOn!.Value);

            LicenseKeyData life = codec.TryRead(maker.Issue(LicensePlan.Lifetime, Machine, 45).Key)!;
            Assert.True(life.ExpiresOn == null, "a lifetime key has no end date, whatever --days says");
            Assert.Equal(4u, life.Serial);
            Assert.True(monthly.Message().Contains(monthly.Key) && monthly.Message().Contains(Machine), "the message for the customer holds the key and the machine code");
        });

        Check.Run("issue: a wrong machine code, wrong days or missing keys are friendly errors and record nothing", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            Assert.Throws("Set up now", () => maker.Issue(LicensePlan.Annual, Machine));
            maker.CreatePair();
            Assert.Throws("not a machine code", () => maker.Issue(LicensePlan.Annual, "hello"));
            Assert.Throws("not a machine code", () => maker.Issue(LicensePlan.Annual, null));
            Assert.Throws("1 to 3660", () => maker.Issue(LicensePlan.Annual, Machine, 0));
            Assert.Throws("1 to 3660", () => maker.Issue(LicensePlan.Annual, Machine, 4000));
            Assert.Equal(0, maker.History().Count);
        });

        Check.Run("the machine code is found in a pasted e-mail, a key is found in a pasted message", () =>
        {
            Assert.Equal(Machine, KeyMaker.FindMachineCode("abcde-fghjg"));
            Assert.Equal(Machine, KeyMaker.FindMachineCode("ABCDEFGHJG"));
            Assert.Equal(Machine, KeyMaker.FindMachineCode("Hi, my machine code is abcde-fghjk, please send the key. Thanks!"));
            Assert.True(KeyMaker.FindMachineCode("Hello there, how much for a year?") == null);
            Assert.True(KeyMaker.FindMachineCode("   ") == null);

            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            maker.CreatePair();
            IssuedKey issued = maker.Issue(LicensePlan.Annual, Machine);
            Assert.Equal(issued.Key, KeyMaker.FindKey(issued.Message())!);
            Assert.Equal(issued.Key, KeyMaker.FindKey("  " + issued.Key.ToLowerInvariant().Replace("-", " ") + " ")!.ToUpperInvariant().Replace(" ", "-"));
            Assert.True(KeyMaker.FindKey("no key in here") == null);
        });

        Check.Run("check: valid, ended and lifetime keys, the customer from the list, a key from another pair, a damaged key", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            maker.CreatePair();
            IssuedKey monthly = maker.Issue(LicensePlan.Monthly, Machine, 10, "Abebe Trading");
            IssuedKey life = maker.Issue(LicensePlan.Lifetime, Machine);

            KeyCheck ok = maker.Check(monthly.Key);
            Assert.True(ok.IsValid && ok.Data!.Plan == LicensePlan.Monthly);
            Assert.True(ok.Lines.Any(l => l.Contains("10 days left")), "days left are shown");
            Assert.True(ok.Lines.Any(l => l.Contains("Abebe Trading")), "the customer comes from the list");
            Assert.True(maker.Check(monthly.Message()).IsValid, "a whole pasted message works too");

            rig.Clock.Advance(TimeSpan.FromDays(13));
            Assert.True(maker.Check(monthly.Key).Lines.Any(l => l.Contains("Ended on") && l.Contains("3 days ago")));
            Assert.True(maker.Check(life.Key).Lines.Any(l => l.Contains("Never ends")));

            Assert.False(maker.Check(monthly.Key.Substring(0, monthly.Key.Length - 2) + "00").IsValid, "a changed key is refused");
            Assert.False(maker.Check("garbage").IsValid);
            Assert.False(maker.Check("").IsValid);

            using var other = new Rig(root);
            KeyMaker stranger = other.Maker();
            stranger.CreatePair();
            Assert.False(stranger.Check(monthly.Key).IsValid, "a key made with another pair is not valid");
        });

        Check.Run("history: newest first, commas removed from names, old six-column lines and damaged lines handled", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            maker.CreatePair();
            maker.Issue(LicensePlan.Annual, Machine, null, "  Abebe,  Trading\r\nPLC ");
            maker.Issue(LicensePlan.Lifetime, Machine);
            File.AppendAllText(maker.HistoryPath, "this line is damaged" + Environment.NewLine);
            File.AppendAllText(maker.HistoryPath, "01/01/2026,KKKKK-KKKKK,Monthly,01/02/2026,9,SOMEKEY" + Environment.NewLine);   // the older format

            IReadOnlyList<IssuedRecord> rows = maker.History();
            Assert.Equal(3, rows.Count);
            Assert.Same(new uint[] { 9, 2, 1 }, rows.Select(r => r.Serial));
            Assert.Equal("Abebe Trading PLC", rows[2].Customer);
            Assert.Equal("", rows[0].Customer);
            Assert.Equal("never", rows[1].Ends);
            Assert.Equal(10u, maker.Issue(LicensePlan.Monthly, Machine).Data.Serial);   // numbering continues after the highest serial
        });

        Check.Run("backup copies the keys and the list into a dated folder, never next to the original, never over an earlier backup", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            Assert.Throws("nothing to back up", () => maker.BackupTo(Path.Combine(rig.Root, "usb")));
            maker.CreatePair();
            maker.Issue(LicensePlan.Annual, Machine);

            string usb = Path.Combine(rig.Root, "usb");
            string first = maker.BackupTo(usb);
            Assert.True(first.EndsWith("Mizan-keys-2026-11-30"), first);
            foreach (string name in new[] { KeyMaker.PrivateFileName, KeyMaker.PublicFileName, KeyMaker.HistoryFileName })
                Assert.Equal(File.ReadAllText(Path.Combine(maker.KeyFolder, name)), File.ReadAllText(Path.Combine(first, name)));
            string second = maker.BackupTo(usb);
            Assert.True(second != first && second.EndsWith("-2") && Directory.Exists(first), "a second backup the same day gets its own folder");
            Assert.Throws("not a backup", () => maker.BackupTo(maker.KeyFolder));
        });

        Check.Run("settings: saved and loaded; a damaged file is ignored; LicenseKeys.cs is found from a folder inside the repository", () =>
        {
            using var rig = new Rig(root);
            string file = Path.Combine(rig.Root, "settings", "settings.json");
            new KeyMakerSettings { KeyFolder = rig.Keys, ProgramKeyFile = rig.ProgramFile }.Save(file);
            KeyMakerSettings back = KeyMakerSettings.Load(file);
            Assert.Equal(rig.Keys, back.KeyFolder!);
            Assert.Equal(rig.ProgramFile, back.ProgramKeyFile!);

            File.WriteAllText(file, "{ not json");
            Assert.True(KeyMakerSettings.Load(file).KeyFolder == null, "a damaged settings file is treated as empty");
            Assert.True(KeyMakerSettings.Load(Path.Combine(rig.Root, "none.json")).KeyFolder == null);

            string deep = Path.Combine(rig.Repo, "tools", "Mizan.KeyGen.Ui", "bin", "Release", "net10.0");
            Directory.CreateDirectory(deep);
            Assert.Equal(rig.ProgramFile, KeyMaker.FindProgramKeyFile(deep)!);
            Assert.Equal(rig.ProgramFile, KeyMaker.FindProgramKeyFile(null, Path.Combine(rig.Root, "nowhere"), deep)!);
            Assert.True(KeyMaker.FindProgramKeyFile(Path.Combine(rig.Root, "keys")) == null, "no LicenseKeys.cs near the key folder");
            Assert.Equal(rig.ProgramFile, KeyMaker.ProgramKeyFileIn(rig.Repo)!);
            Assert.Equal(rig.ProgramFile, KeyMaker.ProgramKeyFileIn(rig.Root)!);                       // the folder above the repository
            Assert.Equal(rig.ProgramFile, KeyMaker.ProgramKeyFileIn(Path.GetDirectoryName(rig.ProgramFile))!);   // the Licensing folder itself
            Assert.True(KeyMaker.ProgramKeyFileIn(rig.Keys) == null);

            // a saved path that no longer exists falls back to searching
            var gone = new KeyMakerSettings { KeyFolder = rig.Keys, ProgramKeyFile = Path.Combine(rig.Root, "moved", "LicenseKeys.cs") };
            Assert.Equal(rig.ProgramFile, gone.Resolve(deep).Program!);
        });

        Check.Run("keys from an earlier setup (the old tool left them in tools\\...\\bin\\Debug) are found, ranked, and copied to the safe folder", () =>
        {
            using var rig = new Rig(root);
            string oldFolder = Path.Combine(rig.Repo, "tools", "Mizan.KeyGen", "bin", "Debug", "net10.0");
            var old = new KeyMaker(oldFolder, rig.ProgramFile, rig.Clock);
            old.CreatePair();                                           // the program now trusts these keys
            old.Issue(LicensePlan.Annual, Machine);
            old.Issue(LicensePlan.Annual, Machine);

            string stray = Path.Combine(oldFolder, "[folder]");         // a second pair somewhere else, not the program's
            new KeyMaker(stray, null, rig.Clock).CreatePair(applyToProgram: false);
            string junk = Path.Combine(rig.Repo, "tools", "junk");
            Directory.CreateDirectory(junk);
            File.WriteAllText(Path.Combine(junk, KeyMaker.PrivateFileName), "not a key");   // unusable: ignored

            KeyMaker fresh = rig.Maker();
            IReadOnlyList<FoundKeys> found = fresh.FindExistingKeys(rig.Repo);
            Assert.Equal(2, found.Count);
            Assert.Equal(Path.GetFullPath(oldFolder), found[0].Folder);
            Assert.True(found[0].MatchesProgram && found[0].KeysIssued == 2, "the keys the program trusts come first");
            Assert.True(!found[1].MatchesProgram && found[1].KeysIssued == 0);
            Assert.Equal(0, rig.Maker(withProgram: false).FindExistingKeys().Count);   // no repository, no start folder: nowhere to look

            fresh.AdoptKeys(found[0].Folder);
            Assert.Equal(SetupState.Ready, fresh.CheckSetup().State);
            Assert.Equal(2, fresh.History().Count);
            Assert.Equal(3u, fresh.Issue(LicensePlan.Monthly, Machine).Data.Serial);    // numbering goes on where it stopped
            Assert.True(File.Exists(old.PrivatePath) && old.History().Count == 2, "the original is left where it was");
            Assert.Same(old.PublicKeyOfPrivate(), fresh.PublicKeyOfPrivate());
            Assert.Equal(0, fresh.FindExistingKeys(rig.Repo).Count(f => f.Folder == fresh.KeyFolder), "the key maker's own folder is never reported");
            Assert.Throws("already exists", () => fresh.AdoptKeys(stray));
        });

        Check.Run("adopting refuses its own folder and a damaged key, and leaves nothing behind", () =>
        {
            using var rig = new Rig(root);
            KeyMaker maker = rig.Maker();
            string bad = Path.Combine(rig.Root, "bad");
            Directory.CreateDirectory(bad);
            File.WriteAllText(Path.Combine(bad, KeyMaker.PrivateFileName), "garbage");
            Assert.Throws("not a usable private key", () => maker.AdoptKeys(bad));
            Assert.False(maker.HasKeys);
            Assert.False(Directory.Exists(maker.KeyFolder) && Directory.GetFiles(maker.KeyFolder).Length > 0, "no half-copied files");
            Assert.Throws("There is no private key", () => maker.AdoptKeys(Path.Combine(rig.Root, "nothing-here")));
            maker.CreatePair();
            Assert.Throws("already in the key folder", () => maker.AdoptKeys(maker.KeyFolder));
        });

        Check.Section("Key maker window (view-model)");

        Check.Run("first run: the window offers Set up now; one click makes the keys, fixes the program and remembers the folders", () =>
        {
            using var rig = new Rig(root);
            string settings = Path.Combine(rig.Root, "settings.json");
            var host = new FakeHost();
            var vm = Open(rig, host, settings);

            Assert.True(vm.NeedsSetup && !vm.CanMakeKeys && !vm.IsReady);
            Assert.False(vm.MakeKeyCommand.CanExecute(null));
            vm.SetupNowCommand.Execute(null);
            Assert.True(vm.IsReady && vm.CanMakeKeys && vm.HasKeys && !vm.NeedsSetup);
            Assert.False(vm.NoticeIsError);
            Assert.Contains("rebuild", vm.Notice);
            Assert.False(vm.SetupNowCommand.CanExecute(null), "the setup button is gone once it has been done");

            KeyMakerSettings saved = KeyMakerSettings.Load(settings);
            Assert.Equal(rig.Keys, saved.KeyFolder!);
            Assert.Equal(rig.ProgramFile, saved.ProgramKeyFile!);
        });

        Check.Run("make key: paste a whole e-mail, pick the plan, Make key - the key is made, the message is copied, the list shows it", () =>
        {
            using var rig = new Rig(root);
            var host = new FakeHost();
            var vm = Open(rig, host);
            vm.SetupNowCommand.Execute(null);

            host.Clipboard = "Good morning, our machine code is abcde-fghjk. How much is a year?";
            vm.PasteMachineCommand.Execute(null);
            Assert.Equal(Machine, vm.MachineText);
            Assert.True(vm.MachineOk && !vm.MachineBad);
            Assert.Equal("Machine code: " + Machine, vm.MachineStatus);

            vm.IsAnnual = true;
            Assert.True(vm.IsAnnual && !vm.IsMonthly && !vm.IsLifetime && vm.DaysVisible);
            Assert.Equal("Works until " + TimeFormat.Date(rig.Clock.Now.Date.AddDays(366)), vm.EndsPreview);
            vm.Customer = "Abebe Trading";
            Assert.True(vm.MakeKeyCommand.CanExecute(null));
            vm.MakeKeyCommand.Execute(null);

            Assert.False(vm.NoticeIsError, vm.Notice);
            Assert.True(vm.HasResult);
            Assert.True(new LicenseKeyCodec(rig.Maker().PublicKeyOfPrivate()).TryRead(vm.ResultKey) != null, "the shown key is a real, valid key");
            Assert.Equal(1, host.Copied.Count);
            Assert.Contains(vm.ResultKey, host.Copied[0]);
            Assert.Contains(Machine, vm.ResultSummary);
            Assert.Equal("", vm.MachineText);                 // cleared, so the same key is not made twice by accident
            Assert.Equal("", vm.Customer);
            Assert.False(vm.MakeKeyCommand.CanExecute(null));
            Assert.Equal(1, vm.Rows.Count);
            Assert.Equal("Abebe Trading", vm.Rows[0].Customer);
            Assert.Equal("1 key", vm.HistoryCount);
        });

        Check.Run("make key: lifetime hides the days, wrong days are explained, a failing clipboard does not lose the key", () =>
        {
            using var rig = new Rig(root);
            var host = new FakeHost();
            var vm = Open(rig, host);
            vm.SetupNowCommand.Execute(null);

            vm.IsLifetime = true;
            Assert.False(vm.DaysVisible);
            Assert.Equal("Never ends", vm.EndsPreview);
            vm.IsMonthly = true;
            Assert.True(vm.DaysVisible);
            Assert.Contains("31", vm.DaysHint);

            vm.MachineText = Machine;
            vm.DaysText = "abc";
            Assert.Contains("1 to 3660", vm.EndsPreview);
            vm.MakeKeyCommand.Execute(null);
            Assert.True(vm.NoticeIsError && !vm.HasResult, "nothing is made while the days are wrong");
            Assert.Equal(0, vm.Rows.Count);

            vm.DaysText = "45";
            Assert.Equal("Works until " + TimeFormat.Date(rig.Clock.Now.Date.AddDays(45)), vm.EndsPreview);
            host.ClipboardFails = true;
            vm.MakeKeyCommand.Execute(null);
            Assert.True(vm.HasResult && vm.ResultKey.Length > 0, "the key is made and shown even when copying fails");
            Assert.Contains("Copy message", vm.Notice);
            Assert.Equal(1, vm.Rows.Count);

            vm.MachineText = "not a code";
            Assert.True(vm.MachineBad && !vm.MakeKeyCommand.CanExecute(null));
        });

        Check.Run("keys sold: filter by customer, machine or plan; days left are shown; Renew fills the Make key tab", () =>
        {
            using var rig = new Rig(root);
            var host = new FakeHost();
            var vm = Open(rig, host);
            vm.SetupNowCommand.Execute(null);

            KeyMaker maker = rig.Maker();
            maker.Issue(LicensePlan.Monthly, Machine, 31, "Abebe Trading");
            maker.Issue(LicensePlan.Lifetime, "KKKKK-KKKKK", null, "Chala Mills");
            vm.RefreshCommand.Execute(null);
            Assert.Equal(2, vm.Rows.Count);
            Assert.Equal("Chala Mills", vm.Rows[0].Customer);                    // newest first
            Assert.Equal("never ends", vm.Rows[0].Status);
            Assert.Equal("31 days left", vm.Rows[1].Status);

            vm.HistoryFilter = "abebe";
            Assert.Equal(1, vm.Rows.Count);
            Assert.Equal("1 of 2 keys", vm.HistoryCount);
            vm.HistoryFilter = "lifetime";
            Assert.Equal("Chala Mills", vm.Rows[0].Customer);
            vm.HistoryFilter = "no such customer";   // (not "zzz": every lifetime key contains it)
            Assert.True(vm.Rows.Count == 0 && vm.HasHistory);
            vm.HistoryFilter = "";

            rig.Clock.Advance(TimeSpan.FromDays(40));
            vm.RefreshCommand.Execute(null);
            HistoryRow monthly = vm.Rows.First(r => r.Plan == "Monthly");
            Assert.True(monthly.IsEnded && monthly.Status == "ended 9 days ago", monthly.Status);

            vm.TabIndex = 1;
            vm.RenewCommand.Execute(monthly);
            Assert.Equal(0, vm.TabIndex);
            Assert.Equal(Machine, vm.MachineText);
            Assert.Equal("Abebe Trading", vm.Customer);
            Assert.True(vm.IsMonthly);

            vm.CopyRowKeyCommand.Execute(monthly);
            Assert.Equal(monthly.Key, host.Copied.Last());
        });

        Check.Run("earlier keys found: the window offers Copy found keys instead of Set up now, and one click keeps the keys, the list and the numbering", () =>
        {
            using var rig = new Rig(root);
            string oldFolder = Path.Combine(rig.Repo, "tools", "Mizan.KeyGen", "bin", "Debug", "net10.0");
            var old = new KeyMaker(oldFolder, rig.ProgramFile, rig.Clock);
            old.CreatePair();
            old.Issue(LicensePlan.Annual, Machine, null, "Own test");
            string programBefore = rig.ProgramText;

            var host = new FakeHost();
            var vm = new KeyMakerViewModel(host, new KeyMakerSettings { KeyFolder = rig.Keys, ProgramKeyFile = rig.ProgramFile },
                Path.Combine(rig.Root, "settings.json"), rig.Clock, rig.Repo);
            Assert.True(vm.NeedsSetup && vm.HasFoundKeys && !vm.ShowSetupNow);
            Assert.False(vm.SetupNowCommand.CanExecute(null), "a new pair would stop every key already made");
            Assert.True(vm.UseFoundKeysCommand.CanExecute(null));
            Assert.Equal("Keys from an earlier setup were found", vm.SetupHeadline);
            Assert.Contains("trusts", vm.SetupDetail);
            Assert.Contains("1 key was made", vm.SetupDetail);

            vm.UseFoundKeysCommand.Execute(null);
            Assert.False(vm.NoticeIsError, vm.Notice);
            Assert.True(vm.IsReady && vm.HasKeys && !vm.HasFoundKeys && !vm.UseFoundKeysCommand.CanExecute(null));
            Assert.Equal(1, vm.Rows.Count);
            Assert.Equal("Own test", vm.Rows[0].Customer);
            Assert.Equal(programBefore, rig.ProgramText);                // the program's key was never touched
            Assert.Equal(Path.GetFullPath(rig.Keys), KeyMakerSettings.Load(Path.Combine(rig.Root, "settings.json")).KeyFolder!);

            vm.MachineText = Machine;
            vm.MakeKeyCommand.Execute(null);
            Assert.Equal("#2", vm.Rows[0].Serial);
        });

        Check.Run("check a key: pasted from the clipboard it is explained live; garbage is marked invalid", () =>
        {
            using var rig = new Rig(root);
            var host = new FakeHost();
            var vm = Open(rig, host);
            vm.SetupNowCommand.Execute(null);
            IssuedKey issued = rig.Maker().Issue(LicensePlan.Annual, Machine, null, "Abebe Trading");

            Assert.False(vm.HasCheck);
            host.Clipboard = "Here is the key: " + issued.Key;
            vm.PasteKeyCommand.Execute(null);
            Assert.True(vm.CheckIsValid && !vm.CheckIsInvalid);
            Assert.Equal("Valid key", vm.CheckHeadline);
            Assert.Contains("Abebe Trading", vm.CheckBody);
            Assert.Contains(Machine, vm.CheckBody);

            vm.CheckText = "XXXX-YYYY";
            Assert.True(vm.CheckIsInvalid && !vm.CheckIsValid);
            vm.CheckText = "";
            Assert.False(vm.HasCheck);

            host.Clipboard = "";
            vm.PasteKeyCommand.Execute(null);
            Assert.True(vm.NoticeIsError, "an empty clipboard is explained");
        });

        Check.Run("folders: choosing the program folder finds LicenseKeys.cs; a wrong folder is explained; Fix program repairs a mismatch", () =>
        {
            using var rig = new Rig(root);
            var host = new FakeHost();
            string settings = Path.Combine(rig.Root, "settings.json");
            var vm = new KeyMakerViewModel(host, new KeyMakerSettings { KeyFolder = rig.Keys }, settings, rig.Clock, Path.Combine(rig.Root, "nowhere"));

            Assert.True(vm.NeedsSetup && vm.ProgramFile == "not chosen yet");
            vm.SetupNowCommand.Execute(null);                       // no program folder: keys only
            Assert.True(vm.NeedsProgramChoice, "keys are ready, the program folder still has to be chosen");
            Assert.True(vm.CanMakeKeys && !vm.IsReady);
            Assert.Contains("Choose the program folder", vm.Notice);

            host.Folders.Enqueue(Path.Combine(rig.Root, "keys"));   // a folder without LicenseKeys.cs
            vm.ChooseProgramFolderCommand.Execute(null);
            Assert.True(vm.NoticeIsError && vm.NeedsProgramChoice);

            host.Folders.Enqueue(rig.Repo);
            vm.ChooseProgramFolderCommand.Execute(null);
            Assert.True(vm.NeedsProgramFix && !vm.NeedsProgramChoice, "the program holds another key");
            Assert.Contains("Fix program", vm.Notice);
            Assert.Equal(rig.ProgramFile, KeyMakerSettings.Load(settings).ProgramKeyFile!);

            vm.FixProgramCommand.Execute(null);
            Assert.True(vm.IsReady && !vm.NeedsProgramFix);
            Assert.False(vm.FixProgramCommand.CanExecute(null));
        });

        Check.Run("folders: choosing a key folder that already holds keys uses them; a cancelled dialog changes nothing; backup and open folder work", () =>
        {
            using var rig = new Rig(root);
            rig.Maker().CreatePair();                                // keys already exist in rig.Keys
            var host = new FakeHost();
            string elsewhere = Path.Combine(rig.Root, "empty");
            Directory.CreateDirectory(elsewhere);
            var vm = new KeyMakerViewModel(host, new KeyMakerSettings { KeyFolder = elsewhere }, null, rig.Clock, rig.Repo);
            Assert.True(vm.NeedsSetup && !vm.HasKeys);
            Assert.False(vm.BackupCommand.CanExecute(null), "nothing to back up yet");

            host.Folders.Enqueue(null);
            vm.ChooseKeyFolderCommand.Execute(null);
            Assert.Equal(Path.GetFullPath(elsewhere), vm.KeyFolder);

            host.Folders.Enqueue(rig.Keys);
            vm.ChooseKeyFolderCommand.Execute(null);
            Assert.True(vm.IsReady && vm.HasKeys, vm.SetupHeadline);

            string usb = Path.Combine(rig.Root, "usb");
            host.Folders.Enqueue(usb);
            vm.BackupCommand.Execute(null);
            Assert.False(vm.NoticeIsError, vm.Notice);
            Assert.True(Directory.GetDirectories(usb).Length == 1 && File.Exists(Path.Combine(Directory.GetDirectories(usb)[0], KeyMaker.PrivateFileName)));

            vm.OpenKeyFolderCommand.Execute(null);
            Assert.Same(new[] { Path.GetFullPath(rig.Keys) }, host.Opened);
        });
    }

    static KeyMakerViewModel Open(Rig rig, FakeHost host, string? settingsPath = null) =>
        new(host, new KeyMakerSettings { KeyFolder = rig.Keys, ProgramKeyFile = rig.ProgramFile }, settingsPath ?? Path.Combine(rig.Root, "settings.json"), rig.Clock);
}

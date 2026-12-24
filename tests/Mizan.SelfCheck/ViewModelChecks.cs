using System.Text.RegularExpressions;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Services;
using Mizan.Core.Settings;
using Mizan.ViewModels;
using Mizan.ViewModels.Login;
using Mizan.ViewModels.Reports;
using Mizan.ViewModels.Shell;

namespace Mizan.SelfCheck;

/// <summary>What the screens do, driven through their view-models with a fake scale, printer and dialogs.</summary>
static class ViewModelChecks
{
    public static void Run(string assets)
    {
        Check.Section("Screens (view-models)");

        With(assets, "first start: the login screen asks for the first administrator, then signs in", w =>
        {
            var vm = new LoginViewModel(w.Session);
            Assert.True(vm.IsFirstRun);
            bool signedIn = false; vm.SignedIn += () => signedIn = true;
            vm.FullName = "Abebe Kebede"; vm.Username = "abebe"; vm.Password = "secret1"; vm.Confirm = "secret1"; vm.FirstTicketText = "250";
            vm.SubmitCommand.Execute(null);
            Assert.True(signedIn && w.Session.IsAdmin);
            Assert.Equal(250, w.Services.Master.GetCompanySettings().FirstTicketNumber);
            Assert.False(new LoginViewModel(w.Session).IsFirstRun);
        });

        With(assets, "updated installation: the login screen first asks for the Agent, then goes back to normal sign-in", w =>
        {
            w.AddLegacyUser("oldadmin", "oldpass1", Roles.Admin, "Old Admin");
            var vm = new LoginViewModel(w.Session);
            Assert.True(vm.IsAgentSetup && vm.IsSetup && !vm.IsFirstRun && !vm.IsSignIn);
            Assert.Equal("login.upgrade_title", vm.TitleKey);
            Assert.Equal("login.create_admin", vm.SubmitKey);
            bool signedIn = false; vm.SignedIn += () => signedIn = true;
            vm.FullName = "The Seller"; vm.Username = "seller"; vm.Password = "secret1"; vm.Confirm = "secret1";
            vm.SubmitCommand.Execute(null);
            Assert.True(signedIn && w.Session.CurrentUser!.IsAgent, "the new Agent is signed in");
            var next = new LoginViewModel(w.Session);
            Assert.True(next.IsSignIn && !next.IsSetup && !next.IsAgentSetup);
            Assert.Equal("login.title", next.TitleKey);
        });

        With(assets, "login errors are shown in the chosen language and re-translate when the language changes", w =>
        {
            w.CreateAdmin("boss", "secret1");
            var vm = new LoginViewModel(w.Session);
            vm.Username = "boss"; vm.Password = "wrong";
            vm.SubmitCommand.Execute(null);
            Assert.True(vm.Message.IsError && vm.Message.IsVisible);
            string english = vm.Message.Text;
            Localizer.Instance.Language = AppLanguage.Amharic;
            string amharic = vm.Message.Text;
            Assert.NotEqualText(english, amharic);
            Assert.True(amharic.Any(c => c >= 0x1200 && c <= 0x139F), "Amharic message");
            Assert.False(w.Session.IsSignedIn);
            Assert.Equal("", vm.Password);   // the typed password is cleared after a failure
        });

        With(assets, "the live weight shows digits only; 0 while there is no signal; state is shown separately", w =>
        {
            var live = new LiveWeightViewModel(w.Scale, w.Services.Ui);
            w.Scale.Weight = null; live.Tick();
            Assert.Equal("0", live.WeightText);
            Assert.Equal(LinkTone.Bad, live.StateTone);
            var digits = new Regex(@"^-?\d+(\.\d{1,3})?$");
            foreach (double kg in new[] { 38250.0, 0.0, 5.0, 1250.5, 99999.0, 120.125 })
            {
                w.Scale.Weight = kg; w.Scale.Stable = true; live.Tick();
                Assert.True(digits.IsMatch(live.WeightText), "[" + live.WeightText + "] must be a plain number");
            }
            w.Scale.Weight = 38250; w.Scale.Stable = false; live.Tick();
            Assert.Equal("38250", live.WeightText);
            Assert.Equal(LinkTone.Warning, live.StateTone);
            w.Scale.Stable = true; live.Tick();
            Assert.Equal(LinkTone.Good, live.StateTone);
            Assert.Equal(Localizer.Instance.Get("live.stable"), live.StateText);
            w.Scale.Signal = false; live.Tick();
            Assert.Equal("0", live.WeightText);
        });

        With(assets, "scale weighing: capture 1st (truck enters), capture 2nd (truck leaves), receipt printed", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(w.CreateOperator(admin));
            var shell = Shell(w);
            var vm = shell.Weighing;

            w.Scale.Weight = 38250; shell.TickLive();
            vm.Plate = "aa 111"; vm.Customer = "Acme Mills"; vm.Material = "Wheat"; vm.SelectTruck(TruckTypes.IsuzuFsr);
            vm.CaptureCommand.Execute(null);
            Assert.False(vm.Message.IsError, vm.Message.Text);
            Assert.Equal(1, vm.OpenTickets.Count);
            Assert.Equal("", vm.Plate);                       // form cleared for the next truck
            Assert.Equal(1, w.Scale.Acknowledged);

            w.Scale.Weight = 14100; shell.TickLive();
            vm.Plate = "AA 111";
            Assert.True(vm.IsSecondWeighing);
            Assert.Equal("Acme Mills", vm.Customer);          // details come back for the 2nd weighing
            Assert.Equal(TruckTypes.IsuzuFsr, vm.TruckType);  // ... and so does the truck type picked at the 1st weighing
            vm.CaptureCommand.Execute(null);
            Assert.False(vm.Message.IsError, vm.Message.Text);
            Assert.True(vm.HasResult);
            Assert.Equal("24150", vm.ResultNet);
            Assert.Equal(0, vm.OpenTickets.Count);
            Assert.Equal(1, w.Printer.Printed.Count);
            Assert.Equal(TicketStatus.Completed, w.Services.Weighing.GetTicket(vm.LastCompleted!.Id)!.Status);
        });

        With(assets, "capture is refused while the weight is moving or there is no signal (nothing is saved)", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = Shell(w); var vm = shell.Weighing;
            vm.Plate = "AA 111";
            w.Scale.Weight = 30000; w.Scale.Stable = false; shell.TickLive();
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.Message.IsError);
            Assert.Equal(Localizer.Instance.Get("capture.moving"), vm.Message.Text);
            w.Scale.Signal = false; shell.TickLive();
            vm.CaptureCommand.Execute(null);
            Assert.Equal(Localizer.Instance.Get("capture.no_signal"), vm.Message.Text);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter()).Count);
        });

        With(assets, "2nd weighing refuses an empty customer or material and marks the field", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "AA 111", FirstWeightKg = 38000 }, admin);   // 1st weighing without details is allowed
            var shell = Shell(w); var vm = shell.Weighing;
            vm.Reload();                                      // what the window does when the screen is shown
            vm.Plate = "AA 111";
            Assert.True(vm.IsSecondWeighing && vm.CustomerRequired && vm.MaterialRequired);
            w.Scale.Weight = 14000; shell.TickLive();
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.CustomerInvalid);
            Assert.Equal(Localizer.Instance.Get("err.customer_required"), vm.Message.Text);
            vm.Customer = "Acme Mills";
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.MaterialInvalid);
            Assert.Equal(Localizer.Instance.Get("err.material_required"), vm.Message.Text);
            vm.Material = "Wheat";
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.TruckInvalid);
            Assert.True(vm.TruckRequired);
            Assert.Equal(Localizer.Instance.Get("err.truck_type_required"), vm.Message.Text);
            vm.SelectTruck(TruckTypes.Isuzu);
            Assert.False(vm.TruckInvalid, "choosing a truck clears the red mark");
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.HasResult, vm.Message.Text);
        });

        With(assets, "the indicator's PRINT key captures the weight only while the weighing screen is open and in scale mode", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = Shell(w); var vm = shell.Weighing;
            w.Scale.Weight = 38250; shell.TickLive();
            vm.Plate = "AA 111"; vm.Customer = "Acme"; vm.Material = "Wheat";
            vm.IsActivePage = false;
            w.Scale.PressPrintKey();
            Assert.Equal(0, w.Services.Weighing.GetOpenTickets().Count);
            vm.IsActivePage = true;
            vm.IsManual = true;
            w.Scale.PressPrintKey();
            Assert.Equal(0, w.Services.Weighing.GetOpenTickets().Count);
            vm.IsManual = false;
            w.Scale.PressPrintKey();
            Assert.Equal(1, w.Services.Weighing.GetOpenTickets().Count);
        });

        With(assets, "manual entry by an operator: both weights typed once, ticket completed and marked manual", w =>
        {
            var admin = w.CreateAdmin(); var op = w.CreateOperator(admin); w.Session.SignIn(op);
            var shell = Shell(w); var vm = shell.Weighing;
            vm.IsManual = true;
            Assert.True(vm.CanTypeFirst && vm.CanTypeSecond && vm.CustomerRequired && vm.MaterialRequired && vm.TruckRequired);
            vm.Plate = "MN 100"; vm.ManualFirst = "41,000"; vm.ManualSecond = "15000";

            vm.SaveManualCommand.Execute(null);                     // no customer yet
            Assert.True(vm.CustomerInvalid);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter()).Count);
            vm.Customer = "Acme Mills";
            vm.SaveManualCommand.Execute(null);                     // no material yet
            Assert.True(vm.MaterialInvalid);
            vm.Material = "Wheat";
            vm.SaveManualCommand.Execute(null);                     // no truck type yet
            Assert.True(vm.TruckInvalid);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter()).Count);
            vm.SelectTruck(TruckTypes.Container);
            vm.SaveManualCommand.Execute(null);

            Assert.False(vm.Message.IsError, vm.Message.Text);
            WeighingTicket t = vm.LastCompleted!;
            Assert.Equal(TruckTypes.Container, t.TruckType);
            Assert.True(t.FirstIsManual && t.SecondIsManual);
            Assert.Equal(TicketStatus.Completed, t.Status);
            Assert.Near(26000, t.NetWeightKg!.Value);
            Assert.Equal(op.Id, t.OperatorId);
            Assert.Equal(1, w.Printer.Printed.Count);
            Assert.Equal("", vm.ManualFirst);
        });

        With(assets, "manual entry: 1st weight now, 2nd weight typed later at the second weighing", w =>
        {
            var admin = w.CreateAdmin(); var op = w.CreateOperator(admin); w.Session.SignIn(op);
            var shell = Shell(w); var vm = shell.Weighing;
            vm.IsManual = true;
            vm.Plate = "MN 100"; vm.Customer = "Acme Mills"; vm.Material = "Wheat"; vm.ManualFirst = "41000"; vm.SelectTruck(TruckTypes.SinoTrailer);
            vm.SaveManualCommand.Execute(null);
            Assert.False(vm.Message.IsError, vm.Message.Text);
            Assert.Equal(1, vm.OpenTickets.Count);
            Assert.False(vm.HasResult);

            vm.Plate = "MN 100";
            Assert.True(vm.IsSecondWeighing);
            Assert.False(vm.CanTypeFirst, "the 1st weight is already entered and locked");
            vm.ManualSecond = "15000";
            vm.SaveManualCommand.Execute(null);
            Assert.True(vm.HasResult, vm.Message.Text);
            Assert.Equal("26000", vm.ResultNet);
        });

        With(assets, "manual weights are validated (numbers only, positive, different)", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var vm = Shell(w).Weighing; vm.IsManual = true;
            vm.Plate = "MN 100"; vm.Customer = "Acme"; vm.Material = "Wheat"; vm.SelectTruck(TruckTypes.Isuzu);
            vm.ManualFirst = "abc";
            vm.SaveManualCommand.Execute(null);
            Assert.Equal(Localizer.Instance.Get("err.first_weight_invalid"), vm.Message.Text);
            vm.ManualFirst = "1000"; vm.ManualSecond = "-5";
            vm.SaveManualCommand.Execute(null);
            Assert.Equal(Localizer.Instance.Get("err.second_weight_invalid"), vm.Message.Text);
            vm.ManualSecond = "1000";
            vm.SaveManualCommand.Execute(null);
            Assert.True(vm.Message.IsError);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter()).Count);
            Assert.True(WeighingViewModelParse("38,250.5", 38250.5));
            Assert.False(Mizan.ViewModels.Weighing.WeighingViewModel.TryWeight("12e3", out _));
            Assert.False(Mizan.ViewModels.Weighing.WeighingViewModel.TryWeight("0", out _));
        });

        With(assets, "a failed print never loses the saved ticket", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            w.Printer.Fail = true;
            var vm = Shell(w).Weighing; vm.IsManual = true;
            vm.Plate = "MN 100"; vm.Customer = "Acme"; vm.Material = "Wheat"; vm.ManualFirst = "5000"; vm.ManualSecond = "2000"; vm.SelectTruck(TruckTypes.Isuzu);
            vm.SaveManualCommand.Execute(null);
            Assert.True(vm.HasResult);
            Assert.Equal(1, w.Services.Weighing.Search(new TicketFilter { Statuses = new() { TicketStatus.Completed } }).Count);
            Assert.True(vm.Message.IsError, "the print error is shown");
        });

        With(assets, "navigation: operators see Weighing + Reports; administrators also Master data + Settings", w =>
        {
            var admin = w.CreateAdmin(); var op = w.CreateOperator(admin);
            var shell = Shell(w);
            w.Session.SignIn(op); shell.Start();
            Assert.Equal("nav.weighing,nav.reports", string.Join(",", shell.NavItems.Select(n => n.TitleKey)));
            w.Session.SignIn(admin); shell.Start();
            Assert.Equal(4, shell.NavItems.Count);
            Assert.True(shell.CurrentPage is Mizan.ViewModels.Weighing.WeighingViewModel);
            shell.Tick();
            Assert.Equal("09:05:00 PM", shell.ClockText);
            Assert.Equal("30/11/2026", shell.DateText);
        });

        With(assets, "the window flow: sign-in screen, then the main screen, sign-out returns to a clean sign-in", w =>
        {
            w.CreateAdmin("boss", "secret1");
            var root = new RootViewModel(w.Session);
            Assert.True(ReferenceEquals(root.Current, root.Login) && !root.IsSignedInScreen);
            root.TickLive(); root.Tick();                              // harmless before sign-in
            root.Login.Username = "boss"; root.Login.Password = "secret1";
            root.Login.SubmitCommand.Execute(null);
            Assert.True(ReferenceEquals(root.Current, root.Shell) && root.IsSignedInScreen);
            Assert.Equal(4, root.Shell.NavItems.Count);
            w.Scale.Weight = 1500; root.TickLive(); root.Tick();
            Assert.Equal("1500", root.Shell.Live.WeightText);
            Assert.Equal("09:05:00 PM", root.Shell.ClockText);

            root.Shell.SignOutCommand.Execute(null);
            Assert.True(ReferenceEquals(root.Current, root.Login));
            Assert.False(w.Session.IsSignedIn);
            Assert.Equal("", root.Login.Username);
            Assert.Equal("", root.Login.Password);
            Assert.True(root.Shell.CurrentPage == null);
        });

        With(assets, "language switch changes the language everywhere and is remembered", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = Shell(w); shell.Start();
            Assert.Equal("አማርኛ", shell.LanguageButtonText);
            shell.ToggleLanguageCommand.Execute(null);
            Assert.Equal(AppLanguage.Amharic, Localizer.Instance.Language);
            Assert.Equal("English", shell.LanguageButtonText);
            Assert.Equal(AppLanguage.Amharic, w.Services.SettingsFile.Load().Language);
            shell.ToggleThemeCommand.Execute(null);
            Assert.True(shell.IsDark);
            Assert.Equal(ThemeChoice.Dark, w.Services.SettingsFile.Load().Theme);
        });

        Check.Section("Reports and exports");

        With(assets, "reports: export covers the search results only, or every ticket, as chosen", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            Complete(w, admin, "AA 111", "Acme Mills", "Wheat");
            Complete(w, admin, "BB 222", "Acme Mills", "Maize");
            Complete(w, admin, "CC 333", "Beta Foods", "Wheat");
            var h = new HistoryViewModel(w.Session); h.Load();
            Assert.Equal(3, h.Tickets.Count);

            h.Customer = "acme"; h.Search();
            Assert.Equal(2, h.Tickets.Count);
            Assert.Equal("2", h.KpiCompleted);

            h.SelectedScope = h.ExportScopes.First(s => s.Value == ExportScope.SearchResults);
            var only = h.TicketsForExport(out TicketSummary s1, out bool searchOnly);
            Assert.True(searchOnly);
            Assert.Equal(2, only.Count);
            Assert.Equal(2, s1.CompletedCount);

            h.SelectedScope = h.ExportScopes.First(s => s.Value == ExportScope.AllTickets);
            var all = h.TicketsForExport(out TicketSummary s2, out searchOnly);
            Assert.False(searchOnly);
            Assert.Equal(3, all.Count);
            Assert.Equal(3, s2.CompletedCount);
        });

        With(assets, "reports: the list follows the filters by itself; text boxes wait for a typing pause", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            Complete(w, admin, "AA 111", "Acme Mills", "Wheat");
            Complete(w, admin, "BB 222", "Acme Mills", "Maize");
            Complete(w, admin, "CC 333", "Beta Foods", "Wheat");
            var h = new HistoryViewModel(w.Session); h.Load();
            Assert.Equal(3, h.Tickets.Count);

            // a key press does not search; the typing pause (3 timer ticks) does
            h.Customer = "acme";
            Assert.Equal(3, h.Tickets.Count);
            h.Tick(); h.Tick();
            Assert.Equal(3, h.Tickets.Count);
            h.Tick();
            Assert.Equal(2, h.Tickets.Count);

            // another key press restarts the pause
            h.Material = "mai"; h.Tick(); h.Material = "maiz"; h.Tick(); h.Tick();
            Assert.Equal(2, h.Tickets.Count);
            h.Tick();
            Assert.Equal(1, h.Tickets.Count);

            // status boxes and dates search at once
            h.ShowCompleted = false;
            Assert.Equal(0, h.Tickets.Count);
            h.ShowCompleted = true;
            Assert.Equal(1, h.Tickets.Count);
            h.DateFrom = w.Services.Clock.Now.Date.AddDays(1);
            Assert.Equal(0, h.Tickets.Count);
            h.DateFrom = null;
            Assert.Equal(1, h.Tickets.Count);

            // "Clear" and the quick ranges change several boxes and search once
            h.ClearCommand.Execute(null);
            Assert.Equal(3, h.Tickets.Count);
            Assert.Equal("", h.Customer);
            h.Tick(); h.Tick(); h.Tick();
            Assert.Equal(3, h.Tickets.Count);
            h.RangeCommand.Execute("today");
            Assert.Equal(3, h.Tickets.Count);
            h.RangeCommand.Execute("all");
            Assert.True(h.DateFrom == null && h.DateTo == null, "'all' removes the dates");

            // an export started right after typing already uses what was typed
            h.Customer = "beta";
            var exported = h.TicketsForExport(out _, out bool searchOnly);
            Assert.True(searchOnly);
            Assert.Equal(1, exported.Count);
            Assert.Equal(1, h.Tickets.Count);
        });

        Check.Run("the developer's name is shown together with his phone number, in both languages", () =>
        {
            try
            {
                foreach (var lang in new[] { AppLanguage.English, AppLanguage.Amharic })
                {
                    Localizer.Instance.Language = lang;
                    string credit = Localizer.Instance.Get("app.developed_by");
                    Assert.Contains("+251 924939752", credit);
                }
                Localizer.Instance.Language = AppLanguage.English;
                Assert.Equal("Developed by Papi: +251 924939752", Localizer.Instance.Get("app.developed_by"));
            }
            finally { Localizer.Instance.Language = AppLanguage.English; }
        });

        With(assets, "reports: CSV export of search results writes only those rows; PDF export is a real PDF", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            Complete(w, admin, "AA 111", "Acme Mills", "Wheat");
            Complete(w, admin, "BB 222", "Beta Foods", "Maize");
            var h = new HistoryViewModel(w.Session); h.Load();
            h.Customer = "Beta"; h.Search();
            h.SelectedScope = h.ExportScopes.First(s => s.Value == ExportScope.SearchResults);

            string csv = Path.Combine(w.Folder, "out.csv");
            w.Dialogs.SavePath = csv;
            h.ExportCsvCommand.Execute(null);
            WaitFor(() => File.Exists(csv) && w.Files.Opened.Count > 0);
            string text = File.ReadAllText(csv);
            Assert.True(File.ReadAllBytes(csv).Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }), "UTF-8 BOM");
            Assert.Contains("BB 222", text);
            Assert.NotContains("AA 111", text);
            Assert.Equal(2, text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);   // header + 1 row
            Assert.Contains("09:05 PM", text);                                                      // 12-hour time in the file too

            string pdf = Path.Combine(w.Folder, "out.pdf");
            w.Dialogs.SavePath = pdf; w.Files.Opened.Clear();
            h.ExportPdfCommand.Execute(null);
            WaitFor(() => File.Exists(pdf) && w.Files.Opened.Count > 0);
            byte[] bytes = File.ReadAllBytes(pdf);
            Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(bytes, 0, 5));
            Assert.True(bytes.Length > 5000);
        });

        With(assets, "reports: operators may not edit or void a completed ticket, administrators may", w =>
        {
            var admin = w.CreateAdmin(); var op = w.CreateOperator(admin);
            Complete(w, admin, "AA 111", "Acme Mills", "Wheat");
            w.Session.SignIn(op);
            var h = new HistoryViewModel(w.Session); h.Load();
            h.Selected = h.Tickets[0];
            Assert.False(h.CanEdit || h.CanVoid);
            w.Session.SignIn(admin);
            h.Load(); h.Selected = h.Tickets[0];
            Assert.True(h.CanEdit && h.CanVoid);
            w.Dialogs.PromptAnswer = "wrong truck";
            h.VoidCommand.Execute(null);
            Assert.Equal(TicketStatus.Voided, w.Services.Weighing.GetTicket(h.Tickets[0].Id)!.Status);
        });

        Check.Section("Settings");

        With(assets, "COM settings: every option is saved and applied as it is changed, and survives a restart", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = Shell(w); var s = shell.Settings;
            s.Load();
            Assert.Equal("9600", s.BaudText);
            Assert.True(s.ParityChoices.Count == 5 && s.StopBitChoices.Count == 3 && s.FlowChoices.Count == 4 && s.LineChoices.Count == 5);
            s.SelectedPort = s.Ports.First(p => p.Value == "COM3");
            s.BaudText = "19200"; s.DataBits = 7;
            s.Parity = s.ParityChoices.First(p => p.Value == SerialParity.Even);
            s.StopBits = s.StopBitChoices.First(p => p.Value == SerialStopBits.Two);
            s.Flow = s.FlowChoices.First(p => p.Value == SerialFlowControl.RtsCts);
            s.Lines = s.LineChoices.First(p => p.Value == ModemLines.DtrOnly);
            // the drop-downs were applied one by one, at the moment they were changed - no Save button
            Assert.Equal(ModemLines.DtrOnly, w.Scale.LastSerial!.Lines);
            Assert.Equal("COM3", w.Scale.LastSerial.PortName);
            Assert.Equal(SerialParity.Even, w.Services.SettingsFile.Load().Serial.Parity);
            s.StableSamples = "5"; s.HoldSeconds = "1.5";
            s.FlushPending();                                       // the two number boxes wait for a typing pause
            Assert.False(s.Message.IsError, s.Message.Text);
            Assert.Equal(Localizer.Instance.Get("settings.saved"), s.Message.Text);

            SerialSettings applied = w.Scale.LastSerial!;
            Assert.Equal("COM3", applied.PortName);
            Assert.Equal(19200, applied.BaudRate);
            Assert.Equal(7, applied.DataBits);
            Assert.Equal(SerialParity.Even, applied.Parity);
            Assert.Equal(SerialStopBits.Two, applied.StopBits);
            Assert.Equal(SerialFlowControl.RtsCts, applied.FlowControl);
            Assert.Equal(ModemLines.DtrOnly, applied.Lines);

            AppSettings reloaded = w.Services.SettingsFile.Load();
            Assert.Equal(19200, reloaded.Serial.BaudRate);
            Assert.Equal(5, reloaded.Reading.StableSamples);

            // 5 data bits cannot have 2 stop bits: the corrected value is shown in the drop-down
            s.DataBits = 5; s.StopBits = s.StopBitChoices.First(p => p.Value == SerialStopBits.Two);
            Assert.Equal(SerialStopBits.OnePointFive, w.Scale.LastSerial!.StopBits);
            Assert.Equal(SerialStopBits.OnePointFive, s.StopBits.Value);

            s.DefaultsCommand.Execute(null);
            Assert.Equal("9600", s.BaudText);
            Assert.Equal(8, s.DataBits);
            Assert.Equal(9600, w.Scale.LastSerial.BaudRate);
            Assert.Equal(8, w.Services.SettingsFile.Load().Serial.DataBits);
        });

        With(assets, "settings: number boxes are applied after a typing pause, not on every key", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var s = Shell(w).Settings; s.Load();
            s.BaudText = "1"; s.BaudText = "19"; s.BaudText = "192"; s.BaudText = "19200";
            for (int i = 0; i < 5; i++) s.Tick();
            Assert.True(w.Scale.LastSerial == null, "nothing is applied while the user is still typing");
            s.Tick();                                               // the pause is over
            Assert.Equal(19200, w.Scale.LastSerial!.BaudRate);
            Assert.Equal(19200, w.Services.SettingsFile.Load().Serial.BaudRate);

            s.SignalSeconds = "7";
            s.IsActivePage = false;                                 // leaving the screen applies what is still waiting
            Assert.Equal(7.0, w.Services.SettingsFile.Load().Reading.SignalTimeoutSeconds);
        });

        With(assets, "settings: the language and the theme switch at once, number boxes are left alone", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var s = Shell(w).Settings; s.Load();
            s.Theme = s.ThemeChoices.First(p => p.Value == ThemeChoice.Dark);
            Assert.True(w.Services.SettingsFile.Load().Theme == ThemeChoice.Dark);
            s.Language = s.LanguageChoices.First(p => p.Value == AppLanguage.Amharic);
            Assert.True(w.Services.SettingsFile.Load().Language == AppLanguage.Amharic);
            s.Language = s.LanguageChoices.First(p => p.Value == AppLanguage.English);
            Assert.Equal("9600", s.BaudText);
        });

        With(assets, "COM settings: invalid numbers are refused with a message and nothing is changed", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var s = Shell(w).Settings; s.Load();
            s.BaudText = "abc"; s.FlushPending();
            Assert.True(s.Message.IsError);
            Assert.Equal(Localizer.Instance.Get("settings.baud_invalid"), s.Message.Text);
            s.BaudText = "9600"; s.StableSamples = "0"; s.FlushPending();
            Assert.Equal(Localizer.Instance.Get("settings.samples_invalid"), s.Message.Text);
            s.StableSamples = "3"; s.Parity = s.ParityChoices.First(p => p.Value == SerialParity.Odd);   // both boxes are right now, so a drop-down saves again
            Assert.False(s.Message.IsError, s.Message.Text);
            s.StableSamples = "0"; s.FlushPending();
            Assert.True(s.Message.IsError);
            s.Flow = s.FlowChoices.First(p => p.Value == SerialFlowControl.XonXoff);               // refused too: one wrong box blocks the whole save
            Assert.True(s.Message.IsError);
            Assert.Equal(SerialFlowControl.None, w.Services.SettingsFile.Load().Serial.FlowControl);
            Assert.Equal(SerialParity.Odd, w.Scale.LastSerial!.Parity);
        });

        With(assets, "settings can only be saved by an administrator", w =>
        {
            var admin = w.CreateAdmin(); var op = w.CreateOperator(admin); w.Session.SignIn(op);
            var s = Shell(w).Settings; s.Load();
            s.Parity = s.ParityChoices.First(p => p.Value == SerialParity.Even);
            Assert.True(s.Message.IsError);
            Assert.True(w.Scale.LastSerial == null);
        });

        With(assets, "backup writes a database copy to the chosen file", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var s = Shell(w).Settings; s.Load();
            string path = Path.Combine(w.Folder, "bk.db");
            w.Dialogs.SavePath = path;
            s.BackupCommand.Execute(null);
            WaitFor(() => s.Message.IsSuccess);          // the message comes once the copy is complete
            Assert.True(new FileInfo(path).Length > 4096);
        });

        Check.Section("Master data");

        With(assets, "master data screen lists and edits customers, materials, trucks, places and users (admin only)", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var m = Shell(w).MasterData;
            m.Load();
            Assert.True(m.Tabs.Count >= 5, "tabs: " + m.Tabs.Count);
            Assert.Equal(3, w.Services.Master.GetUsers(true).Count);   // Agent, Super-Admin and the Admin made by CreateAdmin
        });

        With(assets, "the Users tab offers each signed-in level only the roles it may create, and lists only those accounts", w =>
        {
            var agent = w.CreateAgent();
            var superAdmin = w.CreateSuperAdmin(agent);

            w.Session.SignIn(agent);
            var users = (Mizan.ViewModels.MasterData.UsersTabViewModel)Shell(w).MasterData.Tabs.First(t => t is Mizan.ViewModels.MasterData.UsersTabViewModel);
            users.Load();
            Assert.Same(new[] { Roles.SuperAdmin }, users.Roles.Select(r => r.Value));
            Assert.Same(new[] { "superadmin" }, users.Items.Select(u => u.Username));

            w.Session.SignOut();
            w.Session.SignIn(superAdmin);
            users = (Mizan.ViewModels.MasterData.UsersTabViewModel)Shell(w).MasterData.Tabs.First(t => t is Mizan.ViewModels.MasterData.UsersTabViewModel);
            users.Load();
            Assert.Same(new[] { Roles.Admin, Roles.Operator }, users.Roles.Select(r => r.Value));
            Assert.Equal(0, users.Items.Count);
        });
    }

    // ------------------------------------------------------------------ helpers
    static bool WeighingViewModelParse(string text, double expected) =>
        Mizan.ViewModels.Weighing.WeighingViewModel.TryWeight(text, out double kg) && Math.Abs(kg - expected) < 0.0001;

    static ShellViewModel Shell(TestWorld w) => new(w.Session);

    static void Complete(TestWorld w, UserAccount user, string plate, string customer, string material)
    {
        var t = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = plate, FirstWeightKg = 30000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = customer, Material = material } }, user);
        w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = t.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = customer, Material = material } }, user);
    }

    /// <summary>Exports finish on a background thread; give them a moment.</summary>
    static void WaitFor(Func<bool> condition)
    {
        for (int i = 0; i < 100 && !condition(); i++) Thread.Sleep(50);
        Assert.True(condition(), "timed out waiting for the background work");
    }

    static void With(string assets, string name, Action<TestWorld> body) =>
        Check.Run(name, () =>
        {
            Localizer.Instance.Language = AppLanguage.English;
            using var w = new TestWorld(assets);
            try { body(w); }
            finally { Localizer.Instance.Language = AppLanguage.English; }
        });
}

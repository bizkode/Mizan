using System.Text;
using Mizan.Core.Domain;
using Mizan.Core.Licensing;
using Mizan.Core.Localization;
using Mizan.Core.Services;
using Mizan.Core.Settings;
using Mizan.ViewModels;
using Mizan.ViewModels.MasterData;
using Mizan.ViewModels.Reports;
using Mizan.ViewModels.Shell;

namespace Mizan.SelfCheck;

/// <summary>The screens' side of the new features: locks and the activation window, batch receipts, detailed reports, success animation.</summary>
static class FeatureChecks
{
    public static void Run(string assets)
    {
        Check.Section("Paid features: locks and activation window");

        With(assets, "the free trial is invisible (no countdown, chip, card or prompt); only licensed and locked show a status", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var lic = w.Session.License;
            Assert.True(lic.IsTrial && lic.IsUnlocked && !lic.IsLocked);
            Assert.Equal("", lic.StatusText);                 // no "x days left" anywhere
            Assert.False(lic.ShowStatusChip, "no chip in the header during the trial");
            Assert.False(lic.ShowStatusLine, "no status line or prompt in the settings card or the activation window");
            Assert.False(lic.ShowLicenseCard, "the licence card is not in the settings page of an administrator during the trial");

            // the minutes passing change nothing on screen: the status never raises a change while the trial runs
            int changes = 0;
            lic.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(lic.StatusText)) changes++; };
            for (int i = 0; i < 14; i++) { w.Clock.Advance(TimeSpan.FromSeconds(1)); lic.Tick(); }
            Assert.Equal(0, changes);

            lic.Message.Clear();
            lic.KeyText = w.IssueKey(LicensePlan.Annual, 366);
            lic.ActivateCommand.Execute(null);
            Assert.True(lic.IsLicensed, lic.Message.Text);
            Assert.True(lic.Message.IsSuccess);
            Assert.Contains("Annual", lic.StatusText);
            Assert.Equal("key", lic.StatusIconKey);
            Assert.Equal("", lic.KeyText);
            Assert.True(lic.ShowStatusChip && lic.ShowStatusLine && lic.ShowLicenseCard, "once licensed the status is shown");
        });

        With(assets, "the end of the trial is noticed only when it comes: locked status, chip and the padlocks appear together", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var lic = w.Session.License;
            Assert.False(lic.ShowStatusChip);
            w.License.ConfigureTrial(w.Agent, 1, 0);          // one hour, no ticket limit
            lic.Refresh();
            Assert.False(lic.ShowStatusChip);

            w.Clock.Advance(TimeSpan.FromHours(2));
            for (int i = 0; i < 15; i++) lic.Tick();           // the 15-second refresh finds the trial over
            Assert.True(lic.IsLocked);
            Assert.True(lic.ShowStatusChip && lic.ShowStatusLine && lic.ShowLicenseCard);
            Assert.Equal(Localizer.Instance.Get("license.status_trial_ended"), lic.StatusText);
            Assert.Equal("lock", lic.StatusIconKey);

            Localizer.Instance.Language = AppLanguage.Amharic;
            Assert.True(lic.StatusText != Localizer.Instance.Get("license.status_trial_off") && lic.StatusText.Length > 0);
            Localizer.Instance.Language = AppLanguage.English;
        });

        With(assets, "the Agent still sees the licence card during the trial (the trial boxes), but no countdown", w =>
        {
            w.CreateAdmin(); w.Session.SignIn(w.Agent);
            var lic = w.Session.License;
            Assert.True(lic.IsTrial && lic.IsAgent);
            Assert.True(lic.ShowLicenseCard, "the Agent sets the trial there");
            Assert.False(lic.ShowStatusLine);
            Assert.Equal("", lic.StatusText);
        });

        With(assets, "a locked feature does nothing and opens the activation window; a key unlocks it again", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = Shell(w); var h = shell.History;
            Complete(w, admin, "AA 111", "Acme Mills", "Wheat");
            h.Load();
            LockEverything(w);

            var lic = w.Session.License;
            Assert.True(lic.IsLocked);
            Assert.False(lic.IsActivationOpen);

            w.Dialogs.SavePath = Path.Combine(w.Folder, "locked.csv");
            h.ExportCsvCommand.Execute(null);
            Assert.True(lic.IsActivationOpen, "clicking a locked feature opens the activation window");
            Assert.Equal(0, w.Dialogs.SaveRequests);
            Assert.False(File.Exists(w.Dialogs.SavePath));
            lic.CloseCommand.Execute(null);

            h.ExportPdfCommand.Execute(null);
            Assert.True(lic.IsActivationOpen && w.Dialogs.SaveRequests == 0);
            lic.CloseCommand.Execute(null);

            h.Selected = h.Tickets[0];
            h.SaveReceiptPdfCommand.Execute(null);
            Assert.True(lic.IsActivationOpen && w.Dialogs.SaveRequests == 0);
            lic.CloseCommand.Execute(null);

            // printing ONE receipt is not a paid feature
            h.PrintCommand.Execute(null);
            Assert.False(lic.IsActivationOpen);
            WaitFor(() => w.Printer.Printed.Count == 1);

            // wrong key: refused with a message, still locked
            lic.OpenCommand.Execute(null);
            lic.KeyText = "ABCD-EFGH";
            lic.ActivateCommand.Execute(null);
            Assert.True(lic.Message.IsError);
            Assert.Equal(Localizer.Instance.Get("err.key_invalid"), lic.Message.Text);
            Assert.True(lic.IsLocked);

            // right key: unlocked, and the export now asks where to save
            lic.KeyText = w.IssueKey(LicensePlan.Monthly, 31);
            lic.ActivateCommand.Execute(null);
            Assert.True(lic.IsUnlocked);
            lic.CloseCommand.Execute(null);
            h.ExportCsvCommand.Execute(null);
            WaitFor(() => File.Exists(w.Dialogs.SavePath));
            Assert.Equal(1, w.Dialogs.SaveRequests);
        });

        With(assets, "the weighing screen's save-receipt-as-PDF is a paid feature; weighing and printing are not", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = Shell(w); var vm = shell.Weighing;
            LockEverything(w);

            w.Scale.Weight = 38000; shell.TickLive();
            vm.Plate = "AA 111"; vm.Customer = "Acme"; vm.Material = "Wheat";
            vm.CaptureCommand.Execute(null);                    // 1st weighing works while locked
            vm.Reload(); vm.Plate = "AA 111"; vm.Customer = "Acme"; vm.Material = "Wheat"; vm.SelectTruck(TruckTypes.Isuzu);
            w.Scale.Weight = 14000; shell.TickLive();
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.HasResult, vm.Message.Text);

            vm.SavePdfLastCommand.Execute(null);
            Assert.True(w.Session.License.IsActivationOpen);
            Assert.Equal(0, w.Dialogs.SaveRequests);
        });

        With(assets, "master data: Customers, Materials, Vehicles and Places lock; Users and Company stay free", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var m = Shell(w).MasterData;
            var paid = m.Tabs.Where(t => t.IsPaid).Select(t => t.GetType().Name).OrderBy(n => n).ToList();
            Assert.Same(new[] { "CustomersTabViewModel", "LocationsTabViewModel", "MaterialsTabViewModel", "VehiclesTabViewModel" }, paid);
            Assert.True(m.Tabs.OfType<UsersTabViewModel>().Single().Feature == null);
            Assert.True(m.Tabs.OfType<CompanyTabViewModel>().Single().Feature == null);

            LockEverything(w);
            var customers = m.Tabs.OfType<CustomersTabViewModel>().Single();
            customers.Load();
            customers.Name = "Locked Co";
            customers.SaveCommand.Execute(null);
            Assert.True(w.Session.License.IsActivationOpen);
            Assert.Equal(0, w.Services.Master.GetCustomers(true).Count(c => c.Name == "Locked Co"));
            w.Session.License.Close();

            var users = m.Tabs.OfType<UsersTabViewModel>().Single();
            users.Load();
            users.Username = "newop"; users.FullName = "New Operator"; users.Password = "pass1234"; users.Confirm = "pass1234";
            users.SaveCommand.Execute(null);
            Assert.False(w.Session.License.IsActivationOpen);
            Assert.True(w.Services.Master.GetUsers(true).Any(u => u.Username == "newop"));
        });

        With(assets, "settings: while locked the serial settings are not saved, the serial monitor is off and backup is refused; printing settings still save", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = Shell(w); var s = shell.Settings;
            s.IsActivePage = true;
            Assert.True(shell.Live.MonitorEnabled, "the monitor runs while the trial runs");
            LockEverything(w);
            Assert.False(shell.Live.MonitorEnabled, "the monitor stops when the licence runs out");

            s.BaudText = "19200"; shell.TickLive(); for (int i = 0; i < 8; i++) shell.TickLive();
            Assert.Equal(9600, w.Session.Settings.Serial.BaudRate);
            Assert.True((w.Scale.LastSerial?.BaudRate ?? 9600) != 19200, "the typed value never reached the scale link");

            s.PrintAfterSave = !s.PrintAfterSave;               // a printing setting: free
            Assert.True(s.Message.IsSuccess);

            s.DefaultsCommand.Execute(null);
            Assert.True(w.Session.License.IsActivationOpen);
            w.Session.License.Close();
            s.RescanCommand.Execute(null);
            Assert.True(w.Session.License.IsActivationOpen);
            w.Session.License.Close();

            w.Dialogs.SavePath = Path.Combine(w.Folder, "bk.db");
            s.BackupCommand.Execute(null);
            Assert.True(w.Session.License.IsActivationOpen);
            Assert.Equal(0, w.Dialogs.SaveRequests);
            w.Session.License.Close();

            // a key brings everything back
            w.Session.License.KeyText = w.IssueKey(LicensePlan.Lifetime, null);
            w.Session.License.ActivateCommand.Execute(null);
            Assert.True(shell.Live.MonitorEnabled);
            s.BaudText = "19200"; for (int i = 0; i < 8; i++) shell.TickLive();
            Assert.Equal(19200, w.Session.Settings.Serial.BaudRate);
        });

        With(assets, "activation window: machine code, offers, contact details, copy / paste and the pre-filled e-mail", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var lic = w.Session.License;
            lic.OpenCommand.Execute(null);
            Assert.True(lic.IsActivationOpen);

            Assert.Equal(MachineCode.From(w.Machine), lic.MachineCode);
            Assert.Equal("mailbekalu@gmail.com", lic.ContactEmail);
            Assert.True(lic.ContactPhone.Length > 5 && lic.ContactTelegram.Length > 3);
            Assert.Same(new[] { LicensePlan.Monthly, LicensePlan.Annual, LicensePlan.Lifetime }, lic.Offers.Select(o => o.Plan));
            Assert.True(lic.Offers.All(o => o.PriceText == Localizer.Instance.Get("license.contact_for_price")), "no prices set: 'contact for price'");
            Assert.Equal(1, lic.Offers.Count(o => o.IsSelected));
            lic.SelectOfferCommand.Execute(lic.Offers[2]);
            Assert.True(lic.Offers[2].IsSelected && lic.Offers.Count(o => o.IsSelected) == 1);

            lic.CopyMachineCodeCommand.Execute(null);
            Assert.Equal(lic.MachineCode, w.Clipboard.Text);
            lic.CopyEmailCommand.Execute(null);
            Assert.Equal("mailbekalu@gmail.com", w.Clipboard.Text);

            lic.RequestKeyCommand.Execute(null);
            string url = w.Files.Urls.Last();
            Assert.True(url.StartsWith("mailto:mailbekalu@gmail.com?", StringComparison.Ordinal), url);
            Assert.Contains(Uri.EscapeDataString(lic.MachineCode), url);
            Assert.Contains(Uri.EscapeDataString(lic.Offers[2].Title), url);

            w.Clipboard.Text = "  " + w.IssueKey(LicensePlan.Annual, 366) + "  ";
            lic.PasteKeyCommand.Execute(null);
            Assert.True(lic.KeyText.Length > 100 && !lic.KeyText.StartsWith(" "), "the pasted key is trimmed");
            Assert.True(lic.ActivateCommand.CanExecute(null));
            lic.KeyText = "";
            Assert.False(lic.ActivateCommand.CanExecute(null), "no key typed: the button waits");

            lic.OpenTelegramCommand.Execute(null);
            Assert.Equal("https://t.me/bekaloo", w.Files.Urls.Last());
            lic.OpenEmailCommand.Execute(null);
            Assert.Equal("mailto:mailbekalu@gmail.com", w.Files.Urls.Last());
        });

        With(assets, "the Agent sets the trial (saved after a typing pause); nobody else can", w =>
        {
            var admin = w.CreateAdmin();
            var lic = w.Session.License;

            w.Session.SignIn(w.Agent);
            Assert.True(lic.IsAgent);
            lic.LoadTrialBoxes();
            Assert.Equal("72", lic.TrialHoursText);
            lic.TrialHoursText = "5"; lic.TrialTicketsText = "10";
            for (int i = 0; i < 7; i++) lic.TickLive();
            Assert.Equal((72, 50), w.License.TrialLimits);       // still waiting for the pause
            lic.TickLive();
            Assert.Equal((5, 10), w.License.TrialLimits);
            Assert.True(lic.TrialMessage.IsSuccess);

            lic.TrialHoursText = "abc";
            for (int i = 0; i < 8; i++) lic.TickLive();
            Assert.True(lic.TrialMessage.IsError);
            Assert.Equal((5, 10), w.License.TrialLimits);

            w.Clock.Advance(TimeSpan.FromHours(6));
            lic.Refresh();
            Assert.True(lic.IsLocked, "5 hours are over");
            lic.RestartTrialCommand.Execute(null);
            Assert.True(lic.IsTrial);

            w.Session.SignOut(); w.Session.SignIn(admin);
            Assert.False(lic.IsAgent);
            lic.TrialHoursText = "999"; for (int i = 0; i < 8; i++) lic.TickLive();
            Assert.True(lic.TrialMessage.IsError);
            Assert.Equal(Localizer.Instance.Get("err.agent_required"), lic.TrialMessage.Text);
            Assert.Equal(5, w.License.TrialLimits.Hours);
        });

        With(assets, "completing tickets counts against a ticket-limited trial and locks the paid features at the last one", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            w.License.ConfigureTrial(w.Agent, 0, 2);
            var shell = Shell(w); var vm = shell.Weighing;
            for (int i = 1; i <= 2; i++)
            {
                w.Scale.Weight = 38000; shell.TickLive();
                vm.Reload();
                vm.Plate = "AA " + i; vm.Customer = "Acme"; vm.Material = "Wheat";
                vm.CaptureCommand.Execute(null);
                vm.Reload(); vm.Plate = "AA " + i; vm.Customer = "Acme"; vm.Material = "Wheat"; vm.SelectTruck(TruckTypes.Isuzu);
                w.Scale.Weight = 14000; shell.TickLive();
                vm.CaptureCommand.Execute(null);
                Assert.True(vm.HasResult, vm.Message.Text);
                if (i == 1) Assert.True(w.Session.License.IsUnlocked);
            }
            Assert.True(w.Session.License.IsLocked, "2 tickets were the trial");
        });

        Check.Section("Batch receipts, detailed reports, success animation");

        With(assets, "batch receipts: tick rows, select all, count, export one copy each as portrait A4 PDF, print", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            for (int i = 1; i <= 5; i++) Complete(w, admin, "AA " + i, i <= 3 ? "Acme Mills" : "Beta Foods", "Wheat");
            w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "ZZ 999", FirstWeightKg = 20000 }, admin);   // an open ticket has no receipt
            var h = Shell(w).History; h.Load();
            Assert.Equal(6, h.Tickets.Count);
            Assert.Equal(0, h.CheckedCount);
            Assert.False(h.ExportSelectedPdfCommand.CanExecute(null));

            // tick two rows by hand; an open ticket cannot be ticked
            h.Tickets.First(r => r.Plate == "AA 1").IsChecked = true;
            h.Tickets.First(r => r.Plate == "AA 2").IsChecked = true;
            h.Tickets.First(r => r.Plate == "ZZ 999").IsChecked = true;
            Assert.Equal(2, h.CheckedCount);
            Assert.Contains("2", h.CheckedText);
            Assert.True(h.ExportSelectedPdfCommand.CanExecute(null) && h.PrintSelectedCommand.CanExecute(null));
            Assert.False(h.Tickets.First(r => r.Plate == "ZZ 999").CanCheck);

            // unticking a row unticks "select all"
            h.AllChecked = true;
            Assert.Equal(5, h.CheckedCount);
            Assert.True(h.AllChecked);
            h.Tickets.First(r => r.Plate == "AA 3").IsChecked = false;
            Assert.False(h.AllChecked);
            Assert.Equal(4, h.CheckedCount);

            // select all follows the current search (and ticks stay while the search changes)
            h.ClearCheckedCommand.Execute(null);
            Assert.Equal(0, h.CheckedCount);
            h.Customer = "beta"; h.Tick(); h.Tick(); h.Tick();
            Assert.Equal(2, h.Tickets.Count);
            h.AllChecked = true;
            Assert.Equal(2, h.CheckedCount);
            h.Customer = ""; h.Tick(); h.Tick(); h.Tick();
            Assert.Equal(6, h.Tickets.Count);
            Assert.Equal(2, h.CheckedCount);
            Assert.Equal(2, h.Tickets.Count(r => r.IsChecked));
            Assert.False(h.AllChecked, "'select all' belonged to the previous search");

            // export: one A4 portrait PDF, 5 receipts -> 3 pages (2 per page)
            h.ClearCheckedCommand.Execute(null);
            h.AllChecked = true;
            string pdf = Path.Combine(w.Folder, "batch.pdf");
            w.Dialogs.SavePath = pdf;
            h.ExportSelectedPdfCommand.Execute(null);
            WaitFor(() => File.Exists(pdf) && w.Files.Opened.Contains(pdf) && h.Message.IsSuccess);   // the message follows the file
            byte[] bytes = File.ReadAllBytes(pdf);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
            var pages = System.Text.RegularExpressions.Regex.Match(Encoding.Latin1.GetString(bytes), @"/Type /Pages /Count (\d+)");
            Assert.Equal("3", pages.Groups[1].Value);
            Assert.Contains("595.28 841.89", Encoding.Latin1.GetString(bytes));   // A4 portrait page size
            Assert.True(h.Message.IsSuccess, h.Message.Text);

            // print: one batch job, receipts in ticket order, once each
            h.PrintSelectedCommand.Execute(null);
            WaitFor(() => w.Printer.PrintedBatches.Count == 1 && h.Message.IsSuccess);
            var job = w.Printer.PrintedBatches[0];
            Assert.Equal(5, job.Count);
            Assert.Same(job.Select(r => r.Meta.First().Value).OrderBy(x => x).ToList(), job.Select(r => r.Meta.First().Value));
            Assert.Equal(0, w.Printer.Printed.Count);           // not the dealer + driver printing of a single receipt
        });

        With(assets, "batch receipts are a paid feature: locked, nothing is exported or printed", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            Complete(w, admin, "AA 1", "Acme", "Wheat");
            var h = Shell(w).History; h.Load();
            h.AllChecked = true;
            Assert.Equal(1, h.CheckedCount);
            LockEverything(w);

            w.Dialogs.SavePath = Path.Combine(w.Folder, "locked.pdf");
            h.ExportSelectedPdfCommand.Execute(null);
            Assert.True(w.Session.License.IsActivationOpen);
            Assert.Equal(0, w.Dialogs.SaveRequests);
            w.Session.License.Close();
            h.PrintSelectedCommand.Execute(null);
            Assert.True(w.Session.License.IsActivationOpen);
            Assert.Equal(0, w.Printer.PrintedBatches.Count);
        });

        With(assets, "batch receipts: a printer problem is shown as a message", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            Complete(w, admin, "AA 1", "Acme", "Wheat");
            var h = Shell(w).History; h.Load();
            h.AllChecked = true;
            w.Printer.Fail = true;
            h.PrintSelectedCommand.Execute(null);
            WaitFor(() => h.Message.IsError);
            Assert.Contains("no paper", h.Message.Text);
        });

        With(assets, "detailed reports: only the Super-Admin and the Agent see who took the 1st and the 2nd weighing", w =>
        {
            var agent = w.CreateAgent();
            var superAdmin = w.CreateSuperAdmin(agent);
            var admin = w.Services.Master.SaveUser(superAdmin, new UserAccount { Username = "adm", FullName = "Abel Admin", Role = Roles.Admin }, "pass1234", "pass1234");
            var op = w.Services.Master.SaveUser(superAdmin, new UserAccount { Username = "sara", FullName = "Sara Operator", Role = Roles.Operator }, "pass1234", "pass1234");

            // the 1st weighing by the Admin, the 2nd by the operator
            var open = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "AA 111", FirstWeightKg = 38000, FirstAlibiNr = 123, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme", Material = "Wheat" } }, admin);
            w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 14000, SecondAlibiNr = 124, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme", Material = "Wheat" } }, op);

            foreach (var (user, expected) in new[] { (admin, false), (op, false), (superAdmin, true), (agent, true) })
            {
                w.Session.SignOut(); w.Session.SignIn(user);
                var h = new HistoryViewModel(w.Session); h.Load();
                Assert.Equal(expected, h.IsDetailed);
                h.Selected = h.Tickets[0];
                var lines = h.DetailLines.ToDictionary(l => l.Key, l => l.Value);
                Assert.Equal(expected, lines.ContainsKey(Localizer.Instance.Get("col.operator1")));
                if (!expected) continue;
                Assert.Equal("Abel Admin", lines[Localizer.Instance.Get("col.operator1")]);
                Assert.Equal("Sara Operator", lines[Localizer.Instance.Get("col.operator2")]);
                Assert.Equal("123", lines[Localizer.Instance.Get("col.alibi1")]);
                Assert.Equal("124", lines[Localizer.Instance.Get("col.alibi2")]);
            }
            // the ordinary operator column shows the one who completed the ticket
            w.Session.SignOut(); w.Session.SignIn(op);
            var plain = new HistoryViewModel(w.Session); plain.Load();
            Assert.Equal("Sara Operator", plain.Tickets[0].Operator);
        });

        With(assets, "detailed CSV and PDF exports carry both operators; the ordinary ones do not", w =>
        {
            var agent = w.CreateAgent();
            var superAdmin = w.CreateSuperAdmin(agent);
            var op = w.Services.Master.SaveUser(superAdmin, new UserAccount { Username = "sara", FullName = "Sara Operator", Role = Roles.Operator }, "pass1234", "pass1234");
            var first = w.Services.Master.SaveUser(superAdmin, new UserAccount { Username = "abel", FullName = "Abel First", Role = Roles.Operator }, "pass1234", "pass1234");
            var open = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "AA 111", FirstWeightKg = 38000, FirstAlibiNr = 7, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme", Material = "Wheat" } }, first);
            w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 14000, SecondAlibiNr = 8, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme", Material = "Wheat" } }, op);

            string ordinary = Path.Combine(w.Folder, "ordinary.csv"), detailed = Path.Combine(w.Folder, "detailed.csv");
            w.Session.SignIn(superAdmin);
            var h = new HistoryViewModel(w.Session); h.Load();
            w.Dialogs.SavePath = detailed;
            h.ExportCsvCommand.Execute(null);
            WaitFor(() => h.Message.IsSuccess);          // the message comes after the file is completely written
            string text = File.ReadAllText(detailed);
            Assert.Contains(Localizer.Instance.Get("col.operator1"), text);
            Assert.Contains("Abel First", text);
            Assert.Contains("Sara Operator", text);
            Assert.Contains(",7,8", text);

            // the same data through the exporter without the detail switch (what an Admin gets)
            var rows = w.Services.Weighing.Search(new TicketFilter());
            using (var sw = new StringWriter())
            {
                Core.Reports.TicketCsvExporter.Write(sw, rows, Localizer.English);
                Assert.NotContains(Localizer.English.Get("col.operator1"), sw.ToString());
                Assert.NotContains("Abel First", sw.ToString());
            }

            // PDF: both versions render in both languages
            foreach (bool detail in new[] { false, true })
                foreach (var tr in new[] { Localizer.English, Localizer.Amharic })
                {
                    var info = new Core.Reports.ReportInfo { CompanyName = "RIFT VALLEY", GeneratedAt = w.Clock.Now, Detailed = detail };
                    var pdfAssets = new TestPdfAssets(assets);
                    byte[] pdf = Core.Reports.TicketReportPdf.Build(rows, w.Services.Weighing.Summarize(new TicketFilter()), info, tr, pdfAssets.Fonts, pdfAssets.LogoJpeg);
                    Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
                }
        });

        With(assets, "success animation: plays when a ticket is created or completed, restarts for the next one, hides itself", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = Shell(w); var vm = shell.Weighing;
            Assert.False(vm.ShowSuccess);

            w.Scale.Weight = 38000; shell.TickLive();
            vm.Plate = "AA 111"; vm.Customer = "Acme"; vm.Material = "Wheat";
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.ShowSuccess);
            Assert.Contains("1001", vm.SuccessTitle);
            Assert.Contains("AA 111", vm.SuccessDetail);

            // it hides itself after about 2.4 seconds (24 ticks of 100 ms)
            for (int i = 0; i < 23; i++) vm.Tick();
            Assert.True(vm.ShowSuccess);
            vm.Tick();
            Assert.False(vm.ShowSuccess);

            // the 2nd weighing completes the ticket: plays again; a new one before the end restarts it
            vm.Reload(); vm.Plate = "AA 111"; vm.Customer = "Acme"; vm.Material = "Wheat"; vm.SelectTruck(TruckTypes.Isuzu);
            w.Scale.Weight = 14000; shell.TickLive();
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.ShowSuccess);
            Assert.Contains("24000", vm.SuccessDetail);
            vm.Tick(); vm.Tick();

            w.Scale.Weight = 30000; shell.TickLive();
            vm.Plate = "BB 222"; vm.Customer = "Acme"; vm.Material = "Wheat";
            vm.CaptureCommand.Execute(null);
            Assert.False(vm.ShowSuccess, "off for one tick so the screen restarts the animation");
            vm.Tick();
            Assert.True(vm.ShowSuccess);

            // the words follow the language while the animation is on screen
            string english = vm.SuccessTitle;
            Localizer.Instance.Language = AppLanguage.Amharic;
            Assert.True(vm.SuccessTitle != english, "re-translated");
            Localizer.Instance.Language = AppLanguage.English;
            Assert.Equal(english, vm.SuccessTitle);

            // a refused capture shows no success
            for (int i = 0; i < 30; i++) vm.Tick();
            Assert.False(vm.ShowSuccess);
            w.Scale.Signal = false; shell.TickLive();
            vm.Plate = "CC 333";
            vm.CaptureCommand.Execute(null);
            Assert.False(vm.ShowSuccess);
        });

        With(assets, "manual entry that completes a ticket also plays the animation", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var vm = Shell(w).Weighing;
            vm.IsManual = true;
            vm.Plate = "AA 111"; vm.Customer = "Acme"; vm.Material = "Wheat"; vm.ManualFirst = "38000"; vm.ManualSecond = "14000"; vm.SelectTruck(TruckTypes.Isuzu);
            vm.SaveManualCommand.Execute(null);
            Assert.True(vm.HasResult, vm.Message.Text);
            Assert.True(vm.ShowSuccess);
        });
    }

    // ------------------------------------------------------------------ helpers
    /// <summary>The Agent switches the trial off: every paid feature is locked.</summary>
    static void LockEverything(TestWorld w)
    {
        w.License.ConfigureTrial(w.Agent, 0, 0);
        w.Session.License.Refresh();
        Assert.True(w.Session.License.IsLocked);
    }

    static ShellViewModel Shell(TestWorld w) => new(w.Session);

    static void Complete(TestWorld w, UserAccount user, string plate, string customer, string material)
    {
        var t = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = plate, FirstWeightKg = 30000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = customer, Material = material } }, user);
        w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = t.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = customer, Material = material } }, user);
    }

    /// <summary>Exports and prints finish on background threads; give them a moment.</summary>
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

using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Licensing;
using Mizan.Core.Localization;
using Mizan.Core.Services;
using Mizan.ViewModels;
using Mizan.ViewModels.Activity;
using Mizan.ViewModels.MasterData;
using Mizan.ViewModels.Shell;

namespace Mizan.SelfCheck;

/// <summary>
/// The weighing fee by truck type (the four trucks with an icon and "other"), who may change it, and the activity log of the
/// administrators that the Super-Admin and the Agent can read.
/// </summary>
static class FeeAndActivityChecks
{
    public static void Run(string assets)
    {
        Check.Section("Truck types and their weighing fees");

        With(assets, "the fee schedule: every type, 'other' from the company fee, changes apply to the next ticket only", w =>
        {
            var admin = w.CreateAdmin();
            FeeSchedule fresh = w.Services.Master.GetFeeSchedule();
            foreach (string type in TruckTypes.All) Assert.Equal(0m, fresh.For(type));
            Assert.Equal(0m, fresh.For(null));
            Assert.Equal(0m, fresh.For("SOMETHING"));

            FeeSchedule saved = w.Services.Master.SaveFees(admin, new Dictionary<string, decimal>
            {
                [TruckTypes.Isuzu] = 100m, [TruckTypes.IsuzuFsr] = 150.5m, [TruckTypes.Container] = 300m, [TruckTypes.SinoTrailer] = 450m, [TruckTypes.Other] = 80m
            });
            Assert.Equal(150.5m, saved.For(TruckTypes.IsuzuFsr));
            Assert.Equal(80m, saved.For(TruckTypes.Other));
            Assert.Equal(80m, w.Services.Master.GetCompanySettings().WeighingFeeEtb);   // "other" is the company's standard fee

            // each completed ticket is charged the fee of its own type
            decimal Charged(string plate, string type)
            {
                var open = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = plate, FirstWeightKg = 30000, Details = new TicketDetails { TruckType = type } }, admin);
                return w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
                {
                    TicketId = open.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = type, Customer = "Acme", Material = "Wheat" }
                }, admin).WeighingFeeEtb;
            }
            Assert.Equal(100m, Charged("AA 1", TruckTypes.Isuzu));
            Assert.Equal(150.5m, Charged("AA 2", TruckTypes.IsuzuFsr));
            Assert.Equal(300m, Charged("AA 3", TruckTypes.Container));
            Assert.Equal(450m, Charged("AA 4", TruckTypes.SinoTrailer));
            Assert.Equal(80m, Charged("AA 5", TruckTypes.Other));

            // a new fee applies from the next ticket; the ones already completed keep what they were charged
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 999m });
            Assert.Equal(999m, Charged("AA 6", TruckTypes.Isuzu));
            var sum = w.Services.Weighing.Summarize(new TicketFilter());
            Assert.Equal(100m + 150.5m + 300m + 450m + 80m + 999m, sum.TotalFeeEtb);
        });

        With(assets, "fees are validated; only administrators may change them; unchanged values write nothing", w =>
        {
            var admin = w.CreateAdmin(); var op = w.CreateOperator(admin);
            Assert.Rule("err.fee_negative", () => w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = -1m }));
            Assert.Rule("err.fee_too_big", () => w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = MasterDataService.MaxFee + 1 }));
            Assert.Rule("err.truck_type_invalid", () => w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { ["PLANE"] = 5m }));
            Assert.Rule("err.admin_required", () => w.Services.Master.SaveFees(op, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 5m }));
            Assert.Equal(0m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Isuzu));

            // one bad value refuses the whole save: nothing was half-written
            Assert.Rule("err.fee_negative", () => w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 10m, [TruckTypes.Container] = -5m }));
            Assert.Equal(0m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Isuzu));

            // two decimals; saving the same values again adds no log line
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 10.456m });
            Assert.Equal(10.46m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Isuzu));
            int before = LogCount(w);
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 10.46m });
            Assert.Equal(before, LogCount(w));
        });

        With(assets, "a ticket cannot be completed without a truck type; the type is fixed once completed", w =>
        {
            var admin = w.CreateAdmin();
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 40m, [TruckTypes.Container] = 90m });
            var open = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "AA 111", FirstWeightKg = 30000 }, admin);   // 1st weighing: type optional
            Assert.True(open.TruckType == null);
            Assert.Rule("err.truck_type_required", () => w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = open.Id, SecondWeightKg = 12000, Details = new TicketDetails { Customer = "Acme", Material = "Wheat" }
            }, admin));
            Assert.Rule("err.truck_type_invalid", () => w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = open.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = "BIKE", Customer = "Acme", Material = "Wheat" }
            }, admin));
            Assert.Equal(TicketStatus.Open, w.Services.Weighing.GetTicket(open.Id)!.Status);   // nothing half-saved

            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = open.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme", Material = "Wheat" }
            }, admin);
            Assert.Equal(TruckTypes.Isuzu, done.TruckType);
            Assert.Equal(40m, done.WeighingFeeEtb);

            // correcting the details later cannot change the type (and so cannot change the fee)
            var edited = w.Services.Weighing.UpdateDetails(done.Id,
                new TicketDetails { TruckType = TruckTypes.Container, Customer = "Acme", Material = "Wheat", Explanation = "note" }, admin);
            Assert.Equal(TruckTypes.Isuzu, edited.TruckType);
            Assert.Equal(40m, edited.WeighingFeeEtb);
        });

        With(assets, "the truck type is chosen at the 1st weighing and can still be changed at the 2nd", w =>
        {
            var admin = w.CreateAdmin();
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 40m, [TruckTypes.SinoTrailer] = 400m });
            var open = w.Services.Weighing.StartTicket(new NewTicketRequest
            {
                Plate = "AA 111", FirstWeightKg = 30000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu }
            }, admin);
            Assert.Equal(TruckTypes.Isuzu, open.TruckType);
            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = open.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = TruckTypes.SinoTrailer, Customer = "Acme", Material = "Wheat" }
            }, admin);
            Assert.Equal(400m, done.WeighingFeeEtb);
            Assert.Equal(TruckTypes.SinoTrailer, done.TruckType);

            // a manual entry that carries both weights completes at once, and needs the type as well
            Assert.Rule("err.truck_type_required", () => w.Services.Weighing.StartTicket(new NewTicketRequest
            {
                Plate = "BB 222", FirstWeightKg = 30000, FirstIsManual = true, SecondWeightKg = 12000, SecondIsManual = true,
                Details = new TicketDetails { Customer = "Acme", Material = "Wheat" }
            }, admin));
        });

        With(assets, "FindVehicle looks a plate up without reading the whole list (case and spaces do not matter)", w =>
        {
            var admin = w.CreateAdmin();
            var acme = w.Services.Master.SaveCustomer(admin, new Customer { Name = "Acme" });
            w.Services.Master.SaveVehicle(admin, new Vehicle { LicensePlate = "AA 111", DefaultCustomerId = acme.Id });
            Assert.Equal("Acme", w.Services.Master.FindVehicle("aa 111")!.DefaultCustomerName);   // the usual customer comes along
            Assert.True(w.Services.Master.FindVehicle("ZZ 999") == null);
            Assert.True(w.Services.Master.FindVehicle("  ") == null);
            Assert.True(w.Services.Master.FindVehicle(null) == null);
        });

        Check.Section("Fees and truck types on the screens");

        With(assets, "the weighing screen: five tiles, the chosen one is marked, the fee follows it and the language", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Container] = 1250m });
            var vm = new ShellViewModel(w.Session).Weighing;
            vm.Reload();

            Assert.Same(TruckTypes.All, vm.TruckOptions.Select(o => o.Key));
            Assert.True(vm.TruckOptions.Take(4).All(o => o.HasImage) && !vm.TruckOptions[4].HasImage, "four pictures and the generic 'other' tile");
            Assert.True(vm.TruckType == null && vm.TruckOptions.All(o => !o.IsSelected));
            Assert.Equal(Localizer.Instance.Get("weigh.truck_fee_choose"), vm.TruckFeeText);

            vm.TruckOptions[2].SelectCommand.Execute(null);                      // a tap on the container tile
            Assert.Equal(TruckTypes.Container, vm.TruckType);
            Assert.True(vm.TruckOptions[2].IsSelected && vm.TruckOptions.Count(o => o.IsSelected) == 1, "exactly one tile is marked");
            Assert.Contains("1,250.00", vm.TruckFeeText);
            Assert.Contains("ETB", vm.TruckFeeText);

            string english = vm.TruckOptions[2].Name;
            Localizer.Instance.Language = AppLanguage.Amharic;
            Assert.True(vm.TruckOptions[2].Name != english && vm.TruckFeeText.Contains("ብር"), "names and the fee line follow the language");
            Localizer.Instance.Language = AppLanguage.English;

            vm.SelectTruck("nonsense");
            Assert.True(vm.TruckType == null, "an unknown type selects nothing");
            vm.SelectTruck(TruckTypes.Isuzu);
            vm.ClearForm();
            Assert.True(vm.TruckType == null && vm.TruckOptions.All(o => !o.IsSelected), "Clear also clears the truck type");
        });

        With(assets, "the fee line shows a fee changed in the Fees tab as soon as the screen reloads", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = new ShellViewModel(w.Session);
            shell.Weighing.Reload();
            shell.Weighing.SelectTruck(TruckTypes.Isuzu);
            Assert.Contains("0.00", shell.Weighing.TruckFeeText);

            var fees = (FeesTabViewModel)shell.MasterData.Tabs.First(t => t is FeesTabViewModel);
            fees.Load();
            fees.Rows.First(r => r.Key == TruckTypes.Isuzu).Text = "175";
            fees.SaveCommand.Execute(null);
            Assert.True(fees.Message.IsSuccess, fees.Message.Text);

            shell.Weighing.Reload();
            Assert.Contains("175.00", shell.Weighing.TruckFeeText);
        });

        With(assets, "paid feature: while locked, weighing needs no truck type, tiles do nothing, and every ticket pays the standard fee", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 40m, [TruckTypes.Other] = 100m });
            var shell = new ShellViewModel(w.Session); var vm = shell.Weighing;
            vm.Reload();

            // a ticket opened during the trial, with a type chosen (fee 40 at that time)
            var early = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "EE 1", FirstWeightKg = 30000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu } }, admin);
            Assert.Equal(TruckTypes.Isuzu, early.TruckType);

            w.License.ConfigureTrial(w.Agent, 0, 0);               // the trial ends: everything paid is locked
            w.Session.License.Refresh();
            Assert.True(vm.TruckFeesLocked && !vm.TruckRequired);
            Assert.Contains("100.00", vm.TruckFeeText);            // the line now shows the standard fee

            vm.SelectTruck(TruckTypes.Container);                  // a tap on a (covered) tile does nothing
            Assert.True(vm.TruckType == null && vm.TruckOptions.All(o => !o.IsSelected));

            // the whole screen flow without any truck type
            w.Scale.Weight = 38000; shell.TickLive();
            vm.Plate = "AA 111"; vm.Customer = "Acme"; vm.Material = "Wheat";
            vm.CaptureCommand.Execute(null);
            vm.Reload(); vm.Plate = "AA 111"; vm.Customer = "Acme"; vm.Material = "Wheat";
            w.Scale.Weight = 14000; shell.TickLive();
            vm.CaptureCommand.Execute(null);
            Assert.True(vm.HasResult, vm.Message.Text);
            var done = w.Services.Weighing.Search(new TicketFilter { LicensePlate = "AA 111" }).Single();
            Assert.Equal(100m, done.WeighingFeeEtb);
            Assert.True(done.TruckType == null);

            // the service does not trust the screen: a type sent while locked is ignored, a missing one is fine
            var viaService = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "BB 2", FirstWeightKg = 30000, Details = new TicketDetails { TruckType = TruckTypes.Container } }, admin);
            Assert.True(viaService.TruckType == null);
            var closed = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = viaService.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = TruckTypes.Container, Customer = "Acme", Material = "Wheat" }
            }, admin);
            Assert.Equal(100m, closed.WeighingFeeEtb);
            Assert.True(closed.TruckType == null);

            // typed weights (one step) work without a type as well
            var manual = w.Services.Weighing.StartTicket(new NewTicketRequest
            {
                Plate = "CC 3", FirstWeightKg = 31000, FirstIsManual = true, SecondWeightKg = 11000, SecondIsManual = true,
                Details = new TicketDetails { Customer = "Acme", Material = "Wheat" }
            }, admin);
            Assert.Equal(100m, manual.WeighingFeeEtb);

            // the ticket opened in the trial keeps its type but is charged the standard fee now
            var late = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = early.Id, SecondWeightKg = 12000, Details = new TicketDetails { Customer = "Acme", Material = "Wheat" }
            }, admin);
            Assert.Equal(TruckTypes.Isuzu, late.TruckType);
            Assert.Equal(100m, late.WeighingFeeEtb);

            // a key brings everything back
            var lic = w.Session.License;
            lic.KeyText = w.IssueKey(LicensePlan.Annual, 366);
            lic.ActivateCommand.Execute(null);
            Assert.True(lic.IsUnlocked, lic.Message.Text);
            Assert.True(!vm.TruckFeesLocked);
            vm.Reload();
            vm.Plate = "DD 4"; vm.Customer = "Acme"; vm.Material = "Wheat";
            vm.SelectTruck(TruckTypes.Isuzu);
            Assert.Equal(TruckTypes.Isuzu, vm.TruckType);
            Assert.Contains("40.00", vm.TruckFeeText);
        });

        With(assets, "paid feature: fees by truck type are locked in the service and on the Fees tab, but the standard fee can always be changed", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 40m, [TruckTypes.Other] = 100m });
            var tab = (FeesTabViewModel)new ShellViewModel(w.Session).MasterData.Tabs.First(t => t is FeesTabViewModel);
            tab.Load();
            Assert.True(!tab.PerTypeLocked && tab.Rows.All(r => !r.IsLocked), "during the trial nothing is locked");

            w.License.ConfigureTrial(w.Agent, 0, 0);
            w.Session.License.Refresh();
            Assert.True(tab.PerTypeLocked);
            Assert.True(tab.Rows.Where(r => r.Key != TruckTypes.Other).All(r => r.IsLocked), "the four truck rows are covered");
            Assert.True(!tab.Rows.Single(r => r.Key == TruckTypes.Other).IsLocked, "the standard fee row stays free");

            // service: a changed fee by type is refused, the standard fee and unchanged values are fine
            Assert.Rule("err.feature_locked", () => w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 55m }));
            Assert.Equal(40m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Isuzu));
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 40m, [TruckTypes.Other] = 120m });
            Assert.Equal(120m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Other));

            // screen: typing in a covered row and saving changes only the standard fee
            tab.Load();
            tab.Rows.Single(r => r.Key == TruckTypes.Isuzu).Text = "999";
            tab.Rows.Single(r => r.Key == TruckTypes.Other).Text = "130";
            tab.SaveCommand.Execute(null);
            Assert.True(tab.Message.IsSuccess, tab.Message.Text);
            Assert.False(w.Session.License.IsActivationOpen);
            Assert.Equal(40m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Isuzu));
            Assert.Equal(130m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Other));

            // a key unlocks the rows and the fees by type can be saved
            w.Session.License.KeyText = w.IssueKey(LicensePlan.Annual, 366);
            w.Session.License.ActivateCommand.Execute(null);
            Assert.True(!tab.PerTypeLocked && tab.Rows.All(r => !r.IsLocked));
            tab.Rows.Single(r => r.Key == TruckTypes.Isuzu).Text = "55";
            tab.SaveCommand.Execute(null);
            Assert.Equal(55m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Isuzu));
        });

        With(assets, "the Fees tab: one row per type, typed values are checked, one bad value saves nothing, saved changes are logged", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var tab = (FeesTabViewModel)new ShellViewModel(w.Session).MasterData.Tabs.First(t => t is FeesTabViewModel);
            Assert.True(tab.Feature == null);                                       // always available: it is not a paid feature
            tab.Load();
            Assert.Same(TruckTypes.All, tab.Rows.Select(r => r.Key));
            Assert.True(tab.Rows.All(r => r.Text == "0.00"));

            tab.Rows[0].Text = "120"; tab.Rows[1].Text = "abc";
            tab.SaveCommand.Execute(null);
            Assert.True(tab.Message.IsError && tab.Rows[1].Invalid && !tab.Rows[0].Invalid);
            Assert.Equal(Localizer.Instance.Get("master.fee_invalid"), tab.Message.Text);
            Assert.Equal(0m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Isuzu));   // nothing saved
            tab.Rows[1].Text = "1,500.50";                                   // thousands comma accepted; typing clears the red mark
            Assert.False(tab.Rows[1].Invalid);
            tab.SaveCommand.Execute(null);
            Assert.True(tab.Message.IsSuccess, tab.Message.Text);
            Assert.Equal(120m, w.Services.Master.GetFeeSchedule().For(TruckTypes.Isuzu));
            Assert.Equal(1500.5m, w.Services.Master.GetFeeSchedule().For(TruckTypes.IsuzuFsr));
            Assert.Equal("1500.50", tab.Rows[1].Text);                       // shown again as saved

            tab.Rows[2].Text = "-5";
            tab.SaveCommand.Execute(null);
            Assert.Equal(Localizer.Instance.Get("err.fee_negative"), tab.Message.Text);

            // the Company tab no longer has a fee box: the company fee is the "other" row
            Assert.True(typeof(CompanyTabViewModel).GetProperty("Fee") == null);
        });

        With(assets, "history shows the truck type in the list, the detail panel, the CSV and the PDF report", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.SinoTrailer] = 400m });
            var open = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "AA 111", FirstWeightKg = 30000, Details = new TicketDetails { TruckType = TruckTypes.SinoTrailer } }, admin);
            w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = open.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = TruckTypes.SinoTrailer, Customer = "Acme", Material = "Wheat" }
            }, admin);
            w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "BB 222", FirstWeightKg = 20000 }, admin);       // no type yet

            var history = new ShellViewModel(w.Session).History;
            history.Load();
            var rows = history.Tickets.ToDictionary(r => r.Plate);
            Assert.Equal("Sino truck with trailer", rows["AA 111"].TruckText);
            Assert.Equal("", rows["BB 222"].TruckText);
            Localizer.Instance.Language = AppLanguage.Amharic;
            rows["AA 111"].LanguageChanged();
            Assert.Equal(Localizer.Instance.Get("truck.sino_trailer"), rows["AA 111"].TruckText);
            Localizer.Instance.Language = AppLanguage.English;

            history.Selected = rows["AA 111"];
            Assert.True(history.DetailLines.Any(l => l.Key == "Truck type" && l.Value == "Sino truck with trailer"));

            string csv;
            using (var sw = new StringWriter())
            {
                Core.Reports.TicketCsvExporter.Write(sw, history.Tickets.Select(r => r.Ticket), Localizer.Instance);
                csv = sw.ToString();
            }
            string[] lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            string[] head = lines[0].Split(',');
            int col = Array.IndexOf(head, "Truck type");
            Assert.True(col >= 0, "the CSV has a truck type column");
            Assert.True(lines.Any(l => l.Contains("Sino truck with trailer")));
            Assert.True(lines.Any(l => l.Contains("400.00")), "the fee column carries the type's fee");
        });

        Check.Section("Activity log of the administrators");

        With(assets, "what administrators do is logged with who, when and what; operators' work is not", w =>
        {
            var agent = w.CreateAgent();
            var superAdmin = w.CreateSuperAdmin(agent);
            var admin = w.Services.Master.SaveUser(superAdmin, new UserAccount { Username = "admin", FullName = "Admin Person", Role = Roles.Admin }, "secret1", "secret1");
            var op = w.Services.Master.SaveUser(admin, new UserAccount { Username = "sara", FullName = "Sara Tesfaye", Role = Roles.Operator }, "pass1234", "pass1234");

            w.Clock.Advance(TimeSpan.FromMinutes(5));
            w.Services.Master.SaveCustomer(admin, new Customer { Name = "Acme Mills" });
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Container] = 300m });
            var t = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "AA 111", FirstWeightKg = 30000 }, op);   // an operator's weighing
            w.Services.Weighing.VoidTicket(t.Id, "left without loading", admin);
            w.Services.Auth.SignIn("admin", "secret1");
            w.Services.Auth.SignIn("sara", "pass1234");                                                                     // an operator signs in

            ActivityPage page = w.Services.Activity.Search(superAdmin, new ActivityFilter());
            string[] actions = page.Entries.Select(e => e.Action).ToArray();
            Assert.True(actions.Contains(ActivityActions.CustomerCreated) && actions.Contains(ActivityActions.FeeChanged));
            Assert.True(actions.Contains(ActivityActions.TicketVoided) && actions.Contains(ActivityActions.SignIn));
            Assert.True(actions.Contains(ActivityActions.UserCreated) && actions.Contains(ActivityActions.AgentCreated));
            Assert.True(page.Entries.All(e => e.Username != "sara"), "an operator never appears as the person who did something");
            Assert.Equal(page.Total, page.Entries.Count);

            // newest first, with the person copied into the line
            Assert.True(page.Entries.Zip(page.Entries.Skip(1), (a, b) => a.Id > b.Id).All(x => x));
            ActivityEntry fee = page.Entries.First(e => e.Action == ActivityActions.FeeChanged);
            Assert.Equal("admin", fee.Username);
            Assert.Equal("Admin Person", fee.FullName);
            Assert.Equal(Roles.Admin, fee.Role);
            Assert.Equal(TruckTypes.Container, fee.Subject!);
            Assert.Same(new[] { "0.00", "300.00" }, fee.Args);
            Assert.True(fee.At >= w.Clock.Now.AddMinutes(-1), "stamped with the company clock");

            // the sentence reads in the viewer's language
            Assert.Equal("Changed the fee of Container truck from 0.00 to 300.00 ETB", ActivityDescriber.Describe(fee, Localizer.English));
            Assert.NotEqualText(ActivityDescriber.Describe(fee, Localizer.English), ActivityDescriber.Describe(fee, Localizer.Amharic));
            ActivityEntry voided = page.Entries.First(e => e.Action == ActivityActions.TicketVoided);
            Assert.Equal("Voided ticket 1001: left without loading", ActivityDescriber.Describe(voided, Localizer.English));
        });

        With(assets, "only the Super-Admin and the Agent can read the log", w =>
        {
            var agent = w.CreateAgent();
            var superAdmin = w.CreateSuperAdmin(agent);
            var admin = w.Services.Master.SaveUser(superAdmin, new UserAccount { Username = "admin", FullName = "Admin Person", Role = Roles.Admin }, "secret1", "secret1");
            var op = w.Services.Master.SaveUser(admin, new UserAccount { Username = "sara", FullName = "Sara", Role = Roles.Operator }, "pass1234", "pass1234");

            Assert.True(w.Services.Activity.Search(agent, new ActivityFilter()).Entries.Count > 0);
            Assert.True(w.Services.Activity.Search(superAdmin, new ActivityFilter()).Entries.Count > 0);
            Assert.Rule("err.superadmin_required", () => w.Services.Activity.Search(admin, new ActivityFilter()));
            Assert.Rule("err.superadmin_required", () => w.Services.Activity.Search(op, new ActivityFilter()));
            Assert.Rule("err.superadmin_required", () => w.Services.Activity.Search(null, new ActivityFilter()));

            // a disabled Super-Admin may not read either
            w.Services.Master.SetUserActive(agent, superAdmin.Id, false);
            var stale = w.Services.Master.GetUsers(true).First(u => u.Id == superAdmin.Id);
            Assert.Rule("err.superadmin_required", () => w.Services.Activity.Search(stale, new ActivityFilter()));
        });

        With(assets, "the log can be filtered by text and dates and read page by page", w =>
        {
            var admin = w.CreateAdmin();
            var agent = w.Agent;
            for (int i = 1; i <= 25; i++)
            {
                w.Clock.Advance(TimeSpan.FromHours(10));
                w.Services.Master.SaveCustomer(admin, new Customer { Name = "Customer " + i });
            }
            w.Services.Master.SaveMaterial(admin, new Material { Name = "Wheat" });

            ActivityPage first = w.Services.Activity.Search(agent, new ActivityFilter { Limit = 10 });
            Assert.Equal(10, first.Entries.Count);
            Assert.True(first.Total > 26);
            Assert.Equal("Wheat", first.Entries[0].Subject!);                         // newest first

            long cursor = first.Entries.Last().Id;
            ActivityPage second = w.Services.Activity.Search(agent, new ActivityFilter { Limit = 10, BeforeId = cursor, WithTotal = false });
            Assert.Equal(10, second.Entries.Count);
            Assert.Equal(-1, second.Total);                                           // not counted again when asking for the next page
            Assert.True(second.Entries.All(e => e.Id < cursor));
            Assert.True(!second.Entries.Select(e => e.Id).Intersect(first.Entries.Select(e => e.Id)).Any(), "no line twice");

            Assert.Equal(1, w.Services.Activity.Search(agent, new ActivityFilter { Text = "Customer 7" }).Entries.Count);
            Assert.Equal(1, w.Services.Activity.Search(agent, new ActivityFilter { Text = "wheat" }).Entries.Count);
            Assert.Equal(0, w.Services.Activity.Search(agent, new ActivityFilter { Text = "nothing like this" }).Entries.Count);
            Assert.Equal(0, w.Services.Activity.Search(agent, new ActivityFilter { Text = "100%" }).Entries.Count);       // % and _ are plain characters
            Assert.True(w.Services.Activity.Search(agent, new ActivityFilter { Text = "admin" }).Entries.Count >= 25);     // the person's user name

            DateTime day = w.Clock.Now.Date;
            int today = w.Services.Activity.Search(agent, new ActivityFilter { From = day, To = day }).Total;
            int all = w.Services.Activity.Search(agent, new ActivityFilter()).Total;
            Assert.True(today > 0 && today < all, "a one-day filter finds only that day's lines");
        });

        With(assets, "the log has a sentence in both languages for every action; the describer never throws on odd lines", w =>
        {
            foreach (string action in ActivityActions.All)
            {
                string key = ActivityActions.TextKey(action);
                Assert.True(Strings.Has(key), "a sentence for " + action);
                var odd = new ActivityEntry { Action = action, Username = "u", FullName = "U", Role = Roles.Admin };   // no subject, no values
                Assert.True(ActivityDescriber.Describe(odd, Localizer.English).Length > 0);
                Assert.True(ActivityDescriber.Describe(odd, Localizer.Amharic).Length > 0);
            }
            var unknown = new ActivityEntry { Action = "never_heard_of", Username = "u" };
            Assert.True(ActivityDescriber.Describe(unknown, Localizer.English).Length > 0, "an action from a future version still shows something");
        });

        With(assets, "the Activity page is in the menu of the Super-Admin and the Agent only", w =>
        {
            var agent = w.CreateAgent();
            var superAdmin = w.CreateSuperAdmin(agent);
            var admin = w.Services.Master.SaveUser(superAdmin, new UserAccount { Username = "admin", FullName = "Admin Person", Role = Roles.Admin }, "secret1", "secret1");
            var op = w.Services.Master.SaveUser(admin, new UserAccount { Username = "sara", FullName = "Sara", Role = Roles.Operator }, "pass1234", "pass1234");

            string Menu(UserAccount who)
            {
                w.Session.SignOut(); w.Session.SignIn(who);
                var shell = new ShellViewModel(w.Session); shell.Start();
                return string.Join(",", shell.NavItems.Select(n => n.TitleKey));
            }
            Assert.Equal("nav.weighing,nav.reports", Menu(op));
            Assert.Equal("nav.weighing,nav.reports,nav.master,nav.settings", Menu(admin));
            Assert.Equal("nav.weighing,nav.reports,nav.master,nav.settings,nav.activity", Menu(superAdmin));
            Assert.Equal("nav.weighing,nav.reports,nav.master,nav.settings,nav.activity", Menu(agent));
        });

        With(assets, "the Activity screen: first page, typing pause, dates, 'show older', and a refusal for anybody else", w =>
        {
            var admin = w.CreateAdmin();
            for (int i = 1; i <= 130; i++) w.Services.Master.SaveCustomer(admin, new Customer { Name = "Customer " + i });
            w.Session.SignIn(w.Agent);
            var vm = new ShellViewModel(w.Session).Activity;

            vm.Load();
            Assert.Equal(ActivityViewModel.PageSize, vm.Rows.Count);
            Assert.True(vm.HasMore && !vm.IsEmpty);
            Assert.Contains("of", vm.ResultText);                                       // "Showing 100 of 133 entries"
            Assert.True(vm.Rows[0].WhenText.EndsWith("AM") || vm.Rows[0].WhenText.EndsWith("PM"), "12-hour clock: " + vm.Rows[0].WhenText);
            Assert.True(vm.Rows[0].What.Contains("Customer 130"));

            vm.MoreCommand.Execute(null);
            Assert.True(vm.Rows.Count > ActivityViewModel.PageSize && vm.Rows.Select(r => r.Id).Distinct().Count() == vm.Rows.Count);
            Assert.False(vm.HasMore, "everything is on screen now");

            // the search box waits for a typing pause (3 ticks of 100 ms), then searches
            vm.SearchText = "Customer 77";
            Assert.True(vm.Rows.Count > 1, "not searched yet");
            vm.Tick(); vm.Tick();
            Assert.True(vm.Rows.Count > 1);
            vm.Tick();
            Assert.Equal(1, vm.Rows.Count);
            Assert.Contains("Customer 77", vm.Rows[0].What);

            // the sentences re-translate when the language changes
            string english = vm.Rows[0].What;
            Localizer.Instance.Language = AppLanguage.Amharic;
            vm.Rows[0].LanguageChanged();
            Assert.True(vm.Rows[0].What != english);
            Localizer.Instance.Language = AppLanguage.English;

            vm.SearchText = "nothing like this"; vm.FlushPending();
            Assert.True(vm.IsEmpty && !vm.HasMore);
            vm.ClearCommand.Execute(null);
            Assert.Equal(ActivityViewModel.PageSize, vm.Rows.Count);

            vm.DateFrom = w.Clock.Now.Date.AddDays(5);                                  // the future: nothing there
            Assert.True(vm.IsEmpty);
            vm.RangeCommand.Execute("all");
            Assert.True(!vm.IsEmpty);

            // an Admin has no such page: even if the screen were reached, the service refuses and the screen shows the reason
            w.Session.SignOut(); w.Session.SignIn(admin);
            vm.Load();
            Assert.True(vm.Message.IsError && vm.IsEmpty);
            Assert.Equal(Localizer.Instance.Get("err.superadmin_required"), vm.Message.Text);
        });

        With(assets, "backups, exports, batch receipts and settings changes by an administrator are logged", w =>
        {
            var admin = w.CreateAdmin(); w.Session.SignIn(admin);
            var shell = new ShellViewModel(w.Session);
            Complete(w, admin, "AA 111");

            // backup
            w.Dialogs.SavePath = Path.Combine(w.Folder, "backup.db");
            shell.Settings.BackupCommand.Execute(null);
            WaitFor(() => shell.Settings.Message.IsSuccess);

            // CSV and PDF export of the search results
            shell.History.Load();
            w.Dialogs.SavePath = Path.Combine(w.Folder, "tickets.csv");
            shell.History.ExportCsvCommand.Execute(null);
            WaitFor(() => shell.History.Message.IsSuccess);
            w.Dialogs.SavePath = Path.Combine(w.Folder, "report.pdf");
            shell.History.ExportPdfCommand.Execute(null);
            WaitFor(() => File.Exists(w.Dialogs.SavePath) && shell.History.Message.IsSuccess);

            // a changed serial setting and a changed printing setting
            shell.Settings.Load();
            shell.Settings.PrintAfterSave = !shell.Settings.PrintAfterSave;
            shell.Settings.FlushPending();
            shell.Settings.BaudText = "19200";
            shell.Settings.FlushPending();

            ActivityPage page = w.Services.Activity.Search(w.Agent, new ActivityFilter());
            string[] actions = page.Entries.Select(e => e.Action).ToArray();
            Assert.True(actions.Contains(ActivityActions.BackupMade), "backup");
            Assert.True(actions.Contains(ActivityActions.ExportCsv), "csv export");
            Assert.True(actions.Contains(ActivityActions.ExportPdf), "pdf export");
            Assert.True(actions.Contains(ActivityActions.SettingsChanged), "settings");
            var csv = page.Entries.First(e => e.Action == ActivityActions.ExportCsv);
            Assert.Equal("1", csv.Args[0]);
            Assert.Equal("Exported 1 ticket(s) to CSV", ActivityDescriber.Describe(csv, Localizer.English));
            var changes = page.Entries.Where(e => e.Action == ActivityActions.SettingsChanged).SelectMany(e => e.Args).ToArray();
            Assert.True(changes.Contains(FieldCodes.Printing) && changes.Contains(FieldCodes.SerialPort), string.Join(",", changes));
            Assert.Contains("printing", string.Join(" ", page.Entries.Where(e => e.Action == ActivityActions.SettingsChanged).Select(e => ActivityDescriber.Describe(e, Localizer.English))));

            // an operator doing the same leaves nothing
            int before = page.Total;
            var op = w.CreateOperator(admin);
            before = w.Services.Activity.Search(w.Agent, new ActivityFilter()).Total;          // (creating the operator is the admin's own line)
            w.Session.SignOut(); w.Session.SignIn(op);
            w.Services.Activity.Record(op, ActivityActions.ExportCsv, null, "5");
            Assert.Equal(before, w.Services.Activity.Search(w.Agent, new ActivityFilter()).Total);
        });
    }

    // ------------------------------------------------------------------ helpers
    static int LogCount(TestWorld w) => w.Services.Activity.Search(w.Agent, new ActivityFilter { Limit = 1 }).Total;

    static void Complete(TestWorld w, UserAccount user, string plate)
    {
        var t = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = plate, FirstWeightKg = 30000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu } }, user);
        w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
        {
            TicketId = t.Id, SecondWeightKg = 12000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme", Material = "Wheat" }
        }, user);
    }

    /// <summary>Exports and backups finish on a background thread; give them a moment.</summary>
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

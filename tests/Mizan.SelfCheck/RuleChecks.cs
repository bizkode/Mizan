using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Receipts;
using Mizan.Core.Services;

namespace Mizan.SelfCheck;

/// <summary>The business rules, run through the real services and a real SQLite file.</summary>
static class RuleChecks
{
    static NewTicketRequest First(string plate, double kg, string? customer = "Acme Mills", string? material = "Wheat") => new()
    {
        Plate = plate, FirstWeightKg = kg, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = customer, Material = material }
    };

    public static void Run(string assets)
    {
        Check.Section("Sign-in and users");

        With(assets, "first start: no users, no default account, the first account is the Agent and sets the first ticket number", w =>
        {
            Assert.True(w.Services.Auth.NeedsFirstRunSetup());
            Assert.Rule("err.login_failed", () => w.Services.Auth.SignIn("admin", "admin"));
            Assert.Rule("err.login_failed", () => w.Services.Auth.SignIn("admin", ""));
            UserAccount agent = w.CreateAgent("boss", "secret1", 5001);
            Assert.Equal(Roles.Agent, agent.Role);
            Assert.True(agent.IsAgent && agent.IsSuperAdmin && agent.IsAdmin);
            Assert.False(w.Services.Auth.NeedsFirstRunSetup());
            Assert.Equal(5001, w.Services.Master.GetCompanySettings().FirstTicketNumber);
            Assert.Rule("err.setup_already_done", () => w.CreateAgent("second", "secret2"));
        });

        With(assets, "updated installation: users but no Agent -> the Agent is created next to them, nothing else changes", w =>
        {
            var a = w.Services.Auth;
            Assert.False(a.NeedsAgentSetup(), "a clean installation uses the first-run setup, not the upgrade setup");
            var oldAdmin = w.AddLegacyUser("oldadmin", "oldpass1", Roles.Admin, "Old Admin");
            var oldOperator = w.AddLegacyUser("oldop", "oldpass2", Roles.Operator, "Old Operator");
            Assert.False(a.NeedsFirstRunSetup(), "there are users, so this is not a first start");
            Assert.True(a.NeedsAgentSetup());

            // old accounts keep working before the Agent exists
            Assert.Equal(oldAdmin.Id, a.SignIn("oldadmin", "oldpass1").Id);

            // input is validated and a failed attempt creates nothing
            Assert.Rule("err.fullname_required", () => a.CreateAgentForExistingInstallation(" ", "boss", "secret1", "secret1"));
            Assert.Rule("err.password_mismatch", () => a.CreateAgentForExistingInstallation("Boss", "boss", "secret1", "secret2"));
            Assert.Rule("err.username_exists", () => a.CreateAgentForExistingInstallation("Boss", "oldadmin", "secret1", "secret1"));
            Assert.True(a.NeedsAgentSetup(), "nothing was created by the failed attempts");

            var agent = a.CreateAgentForExistingInstallation("The Seller", "seller", "secret1", "secret1");
            Assert.Equal(Roles.Agent, agent.Role);
            Assert.True(agent.IsAgent && agent.IsSuperAdmin && agent.IsAdmin);
            Assert.False(a.NeedsAgentSetup());
            Assert.False(a.NeedsFirstRunSetup());
            Assert.Equal(3, w.Store.Run(s => s.Users.Count()));
            Assert.Equal(Roles.Operator, w.Store.Run(s => s.Users.GetById(oldOperator.Id))!.Role);
            Assert.Equal(oldAdmin.Id, a.SignIn("oldadmin", "oldpass1").Id);
            Assert.Equal(agent.Id, a.SignIn("seller", "secret1").Id);
            Assert.Rule("err.setup_already_done", () => a.CreateAgentForExistingInstallation("Second", "second", "secret1", "secret1"));
        });

        With(assets, "first account input is validated", w =>
        {
            var a = w.Services.Auth;
            Assert.Rule("err.fullname_required", () => a.CreateFirstAgent(" ", "boss", "secret1", "secret1", 1));
            Assert.Rule("err.username_required", () => a.CreateFirstAgent("Boss", " ", "secret1", "secret1", 1));
            Assert.Rule("err.username_spaces", () => a.CreateFirstAgent("Boss", "the boss", "secret1", "secret1", 1));
            Assert.Rule("err.password_short", () => a.CreateFirstAgent("Boss", "boss", "abc", "abc", 1));
            Assert.Rule("err.password_mismatch", () => a.CreateFirstAgent("Boss", "boss", "secret1", "secret2", 1));
            Assert.Rule("err.first_ticket_invalid", () => a.CreateFirstAgent("Boss", "boss", "secret1", "secret1", 0));
            Assert.True(a.NeedsFirstRunSetup(), "nothing was created by the failed attempts");
        });

        With(assets, "who may create whom: Agent -> Super-Admin -> Admin -> Operator, nobody skips a level", w =>
        {
            UserAccount agent = w.CreateAgent();
            var master = w.Services.Master;
            Assert.Same(new[] { Roles.SuperAdmin }, Roles.CreatableBy(Roles.Agent));
            Assert.Same(new[] { Roles.Admin, Roles.Operator }, Roles.CreatableBy(Roles.SuperAdmin));
            Assert.Same(new[] { Roles.Operator }, Roles.CreatableBy(Roles.Admin));
            Assert.Equal(0, Roles.CreatableBy(Roles.Operator).Count);

            // the Agent can create only a Super-Admin
            Assert.Rule("err.role_not_allowed", () => master.SaveUser(agent, new UserAccount { Username = "a1", FullName = "A", Role = Roles.Admin }, "pass1234", "pass1234"));
            Assert.Rule("err.role_not_allowed", () => master.SaveUser(agent, new UserAccount { Username = "a2", FullName = "A", Role = Roles.Agent }, "pass1234", "pass1234"));
            UserAccount superAdmin = w.CreateSuperAdmin(agent);
            Assert.Equal(Roles.SuperAdmin, superAdmin.Role);
            Assert.True(superAdmin.IsSuperAdmin && superAdmin.IsAdmin && !superAdmin.IsAgent);

            // only a Super-Admin creates an Admin (and operators); never another Super-Admin or an Agent
            UserAccount admin = master.SaveUser(superAdmin, new UserAccount { Username = "adm", FullName = "Adm", Role = Roles.Admin }, "pass1234", "pass1234");
            Assert.True(admin.IsAdmin && !admin.IsSuperAdmin);
            Assert.Rule("err.role_not_allowed", () => master.SaveUser(superAdmin, new UserAccount { Username = "s2", FullName = "S", Role = Roles.SuperAdmin }, "pass1234", "pass1234"));
            Assert.Rule("err.role_not_allowed", () => master.SaveUser(superAdmin, new UserAccount { Username = "s3", FullName = "S", Role = Roles.Agent }, "pass1234", "pass1234"));

            // an Admin creates operators only
            Assert.Rule("err.role_not_allowed", () => master.SaveUser(admin, new UserAccount { Username = "ad2", FullName = "A", Role = Roles.Admin }, "pass1234", "pass1234"));
            UserAccount op = w.CreateOperator(admin);
            Assert.Equal(Roles.Operator, op.Role);

            // an operator manages nobody; an unknown role is rejected
            Assert.Rule("err.admin_required", () => master.SaveUser(op, new UserAccount { Username = "o2", FullName = "O", Role = Roles.Operator }, "pass1234", "pass1234"));
            Assert.Rule("err.role_invalid", () => master.SaveUser(admin, new UserAccount { Username = "x", FullName = "X", Role = "BOSS" }, "pass1234", "pass1234"));
        });

        With(assets, "each level sees and edits only the accounts it may create", w =>
        {
            UserAccount agent = w.CreateAgent();
            UserAccount superAdmin = w.CreateSuperAdmin(agent);
            UserAccount admin = w.Services.Master.SaveUser(superAdmin, new UserAccount { Username = "adm", FullName = "Adm", Role = Roles.Admin }, "pass1234", "pass1234");
            UserAccount op = w.CreateOperator(admin);
            var master = w.Services.Master;

            Assert.Same(new[] { "superadmin" }, master.GetManageableUsers(agent, true).Select(u => u.Username));
            Assert.Same(new[] { "adm", "sara" }, master.GetManageableUsers(superAdmin, true).Select(u => u.Username).OrderBy(n => n));
            Assert.Same(new[] { "sara" }, master.GetManageableUsers(admin, true).Select(u => u.Username));
            Assert.Rule("err.admin_required", () => master.GetManageableUsers(op, true));

            // an Admin cannot touch the Super-Admin above them, nor themselves; the Super-Admin cannot touch the Agent
            Assert.Rule("err.user_not_allowed", () => master.SetUserActive(admin, superAdmin.Id, false));
            Assert.Rule("err.cannot_disable_self", () => master.SetUserActive(admin, admin.Id, false));
            Assert.Rule("err.user_not_allowed", () => master.SetUserActive(superAdmin, agent.Id, false));
            Assert.Rule("err.user_not_allowed", () => master.SaveUser(admin, new UserAccount { Id = superAdmin.Id, Username = "superadmin", FullName = "Hacked", Role = Roles.Operator }, null, null));
            Assert.Rule("err.user_not_allowed", () => w.Services.Auth.ResetPassword(admin, superAdmin.Id, "newpass1", "newpass1"));

            // but a Super-Admin can disable an Admin and reset an operator's password through the Admin
            master.SetUserActive(superAdmin, admin.Id, false);
            Assert.Rule("err.account_disabled", () => w.Services.Auth.SignIn("adm", "pass1234"));
            master.SetUserActive(superAdmin, admin.Id, true);
            w.Services.Auth.ResetPassword(admin, op.Id, "newpass1", "newpass1");
            Assert.Equal("sara", w.Services.Auth.SignIn("sara", "newpass1").Username);
        });

        With(assets, "admin and operator sign in with name + password (name not case-sensitive, password is)", w =>
        {
            UserAccount admin = w.CreateAdmin("boss", "secret1");
            w.CreateOperator(admin, "sara", "pass1234");
            Assert.Equal(Roles.Admin, w.Services.Auth.SignIn("BOSS", "secret1").Role);
            Assert.Equal(Roles.Operator, w.Services.Auth.SignIn("sara", "pass1234").Role);
            Assert.Rule("err.login_failed", () => w.Services.Auth.SignIn("sara", "PASS1234"));
            Assert.Rule("err.login_failed", () => w.Services.Auth.SignIn("nobody", "pass1234"));
        });

        With(assets, "5 wrong passwords lock the name for 30 seconds, then it works again", w =>
        {
            UserAccount admin = w.CreateAdmin("boss", "secret1");
            for (int i = 0; i < 5; i++) Assert.Rule("err.login_failed", () => w.Services.Auth.SignIn("boss", "wrong"));
            Assert.Rule("err.login_locked", () => w.Services.Auth.SignIn("boss", "secret1"));
            w.Clock.Advance(TimeSpan.FromSeconds(31));
            Assert.Equal("boss", w.Services.Auth.SignIn("boss", "secret1").Username);
        });

        With(assets, "a disabled account cannot sign in; nobody can disable themselves", w =>
        {
            UserAccount admin = w.CreateAdmin("boss", "secret1");
            UserAccount op = w.CreateOperator(admin);
            w.Services.Master.SetUserActive(admin, op.Id, false);
            Assert.Rule("err.account_disabled", () => w.Services.Auth.SignIn("sara", "pass1234"));
            Assert.Rule("err.cannot_disable_self", () => w.Services.Master.SetUserActive(admin, admin.Id, false));
            // an Admin cannot edit their own account at all (their level is created by the Super-Admin)
            Assert.Rule("err.user_not_allowed", () => w.Services.Master.SaveUser(admin,
                new UserAccount { Id = admin.Id, Username = "boss", FullName = "Admin Person", Role = Roles.Operator }, null, null));
        });

        With(assets, "only an administrator manages users, master data and company settings", w =>
        {
            UserAccount admin = w.CreateAdmin();
            UserAccount op = w.CreateOperator(admin);
            Assert.Rule("err.admin_required", () => w.Services.Master.SaveCustomer(op, new Customer { Name = "X" }));
            Assert.Rule("err.admin_required", () => w.Services.Master.SaveUser(op, new UserAccount { Username = "z", FullName = "Z" }, "abcd", "abcd"));
            Assert.Rule("err.super_admin_required", () => w.Services.Master.SaveCompanySettings(op, w.Services.Master.GetCompanySettings()));
            Assert.Rule("err.admin_required", () => w.Services.Auth.ResetPassword(op, admin.Id, "newpass", "newpass"));
            w.Services.Master.SaveCustomer(admin, new Customer { Name = "Acme Mills" });
        });

        With(assets, "only the Super-Admin and the Agent change the company details and the receipt logo", w =>
        {
            UserAccount admin = w.CreateAdmin();
            UserAccount super = w.Store.Run(s => s.Users.FindByUsername("superadmin"))!;
            var cs = w.Services.Master.GetCompanySettings();
            cs.CompanyName = "Rift Valley Mills";
            Assert.Rule("err.super_admin_required", () => w.Services.Master.SaveCompanySettings(admin, cs));
            Assert.Equal("Rift Valley Mills", w.Services.Master.SaveCompanySettings(super, cs).CompanyName);
            cs.CompanyName = "Rift Valley Mills PLC";
            Assert.Equal("Rift Valley Mills PLC", w.Services.Master.SaveCompanySettings(w.Agent, cs).CompanyName);

            byte[] jpeg = File.ReadAllBytes(Path.Combine(assets, "mizan_logo.jpg"));
            Assert.True(w.Services.Master.GetCompanyLogo() == null, "a new installation has no receipt logo");
            Assert.Rule("err.super_admin_required", () => w.Services.Master.SaveCompanyLogo(admin, jpeg));
            Assert.Rule("err.logo_invalid", () => w.Services.Master.SaveCompanyLogo(super, new byte[] { 1, 2, 3, 4, 5 }));
            w.Services.Master.SaveCompanyLogo(super, jpeg);
            Assert.True(w.Services.Master.GetCompanyLogo()!.SequenceEqual(jpeg), "the logo comes back exactly as stored");
            Assert.True(w.Services.Activity.Search(w.Agent, new ActivityFilter()).Entries.Any(e => e.Action == ActivityActions.CompanyUpdated), "changing the logo is logged");
            w.Services.Master.SaveCompanyLogo(w.Agent, null);
            Assert.True(w.Services.Master.GetCompanyLogo() == null, "the logo can be removed");
        });

        With(assets, "changing your own password needs the current one", w =>
        {
            UserAccount admin = w.CreateAdmin("boss", "secret1");
            Assert.Rule("err.password_wrong", () => w.Services.Auth.ChangeOwnPassword(admin, "nope", "newpass", "newpass"));
            w.Services.Auth.ChangeOwnPassword(admin, "secret1", "newpass", "newpass");
            Assert.Rule("err.login_failed", () => w.Services.Auth.SignIn("boss", "secret1"));
            Assert.Equal("boss", w.Services.Auth.SignIn("boss", "newpass").Username);
        });

        Check.Section("Weighing rules");

        With(assets, "numbering starts at the number chosen at set-up and counts up", w =>
        {
            UserAccount admin = w.CreateAdmin("boss", "secret1", 7000);
            var t1 = w.Services.Weighing.StartTicket(First("AA 111", 20000), admin);
            var t2 = w.Services.Weighing.StartTicket(First("BB 222", 21000), admin);
            Assert.Equal(7000, t1.TicketNr);
            Assert.Equal(7001, t2.TicketNr);
        });

        With(assets, "scale flow: 1st weighing opens the ticket, 2nd completes it, net and type are calculated", w =>
        {
            UserAccount admin = w.CreateAdmin();
            UserAccount op = w.CreateOperator(admin);
            var open = w.Services.Weighing.StartTicket(First("AA 111", 38250, null, null), op);   // scale weighing: customer / material may still be empty
            Assert.Equal(TicketStatus.Open, open.Status);
            Assert.False(open.IsManual);
            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = open.Id, SecondWeightKg = 14100, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat" }
            }, op);
            Assert.Equal(TicketStatus.Completed, done.Status);
            Assert.Near(24150, done.NetWeightKg!.Value);
            Assert.Equal(TransactionTypes.Inbound, done.TransactionType!);
            Assert.True(done.ExitDateTime.HasValue);
            Assert.Equal(open.TicketNr, done.TicketNr);
        });

        With(assets, "outbound when the 2nd weight is higher", w =>
        {
            UserAccount admin = w.CreateAdmin();
            var open = w.Services.Weighing.StartTicket(First("AA 111", 14000), admin);
            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 38000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat" } }, admin);
            Assert.Equal(TransactionTypes.Outbound, done.TransactionType!);
            Assert.Near(24000, done.NetWeightKg!.Value);
        });

        With(assets, "customer and material cannot be empty at the second weighing", w =>
        {
            UserAccount admin = w.CreateAdmin();
            var open = w.Services.Weighing.StartTicket(First("AA 111", 38250, null, null), admin);
            Assert.Rule("err.customer_required", () => w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 14000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Material = "Wheat" } }, admin));
            Assert.Rule("err.material_required", () => w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 14000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "   " } }, admin));
            Assert.Equal(TicketStatus.Open, w.Services.Weighing.GetTicket(open.Id)!.Status);
        });

        With(assets, "the two weights may not be equal", w =>
        {
            UserAccount admin = w.CreateAdmin();
            var open = w.Services.Weighing.StartTicket(First("AA 111", 20000), admin);
            Assert.Rule("err.weights_equal", () => w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 20000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "A", Material = "B" } }, admin));
        });

        With(assets, "a truck cannot be inside twice; plate is normalised", w =>
        {
            UserAccount admin = w.CreateAdmin();
            var t = w.Services.Weighing.StartTicket(First("aa  111", 20000), admin);
            Assert.Equal("AA 111", t.LicensePlateSnapshot);
            Assert.Rule("err.truck_inside", () => w.Services.Weighing.StartTicket(First("AA 111", 21000), admin));
            Assert.Rule("err.plate_required", () => w.Services.Weighing.StartTicket(First("  ", 21000), admin));
            Assert.Rule("err.first_weight_invalid", () => w.Services.Weighing.StartTicket(First("BB 222", 0), admin));
            Assert.Rule("err.sign_in_first", () => w.Services.Weighing.StartTicket(First("BB 222", 100), null));
        });

        Check.Section("Manual weight entry");

        With(assets, "an operator can type BOTH weights once: the ticket is saved completed with both marked manual", w =>
        {
            UserAccount admin = w.CreateAdmin();
            UserAccount op = w.CreateOperator(admin);
            var req = First("MN 100", 41000);
            req.FirstIsManual = true; req.SecondWeightKg = 15000; req.SecondIsManual = true;
            var t = w.Services.Weighing.StartTicket(req, op);
            Assert.Equal(TicketStatus.Completed, t.Status);
            Assert.True(t.FirstIsManual && t.SecondIsManual && t.IsManual);
            Assert.Near(26000, t.NetWeightKg!.Value);
            Assert.Equal(op.Id, t.OperatorId);
            Assert.Contains("MANUAL(sara)", t.RawSerialPayload ?? "");
        });

        With(assets, "manual 1st weight alone is allowed; the 2nd can then be typed once at the second weighing", w =>
        {
            UserAccount admin = w.CreateAdmin();
            UserAccount op = w.CreateOperator(admin);
            var req = First("MN 100", 41000); req.FirstIsManual = true;
            var open = w.Services.Weighing.StartTicket(req, op);
            Assert.Equal(TicketStatus.Open, open.Status);
            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 15000, SecondIsManual = true, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat" } }, op);
            Assert.Equal(TicketStatus.Completed, done.Status);
            Assert.True(done.FirstIsManual && done.SecondIsManual);
            Assert.Rule("err.ticket_not_open", () => w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 16000, SecondIsManual = true, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat" } }, op));
        });

        With(assets, "manual entry needs customer and material (nothing is saved otherwise)", w =>
        {
            UserAccount admin = w.CreateAdmin();
            var noCustomer = First("MN 100", 41000, " ", "Wheat"); noCustomer.FirstIsManual = true;
            Assert.Rule("err.customer_required", () => w.Services.Weighing.StartTicket(noCustomer, admin));
            var noMaterial = First("MN 100", 41000, "Acme", null); noMaterial.FirstIsManual = true;
            Assert.Rule("err.material_required", () => w.Services.Weighing.StartTicket(noMaterial, admin));
            Assert.Equal(0, w.Services.Weighing.GetOpenTickets().Count);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter()).Count);
        });

        With(assets, "both manual weights must be valid and different; combined entry must be fully manual", w =>
        {
            UserAccount admin = w.CreateAdmin();
            var same = First("MN 100", 41000); same.FirstIsManual = same.SecondIsManual = true; same.SecondWeightKg = 41000;
            Assert.Rule("err.weights_equal", () => w.Services.Weighing.StartTicket(same, admin));
            var zero = First("MN 100", 41000); zero.FirstIsManual = zero.SecondIsManual = true; zero.SecondWeightKg = 0;
            Assert.Rule("err.second_weight_invalid", () => w.Services.Weighing.StartTicket(zero, admin));
            var mixed = First("MN 100", 41000); mixed.FirstIsManual = true; mixed.SecondWeightKg = 1000;   // 2nd not flagged manual
            Assert.Rule("err.combined_needs_manual", () => w.Services.Weighing.StartTicket(mixed, admin));
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter()).Count);
        });

        With(assets, "a failed second step rolls the whole combined entry back (no half ticket, number not used)", w =>
        {
            UserAccount admin = w.CreateAdmin("boss", "secret1", 100);
            w.Services.Master.SaveCustomer(admin, new Customer { Name = "Acme Mills" });
            w.Services.Master.SetCustomerActive(admin, w.Services.Master.GetCustomers(true).First().Id, false);
            var req = First("MN 100", 41000); req.FirstIsManual = req.SecondIsManual = true; req.SecondWeightKg = 1000;
            Assert.Rule("err.customer_inactive", () => w.Services.Weighing.StartTicket(req, admin));
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter()).Count);
            w.Services.Master.SetCustomerActive(admin, w.Services.Master.GetCustomers(true).First().Id, true);
            Assert.Equal(100, w.Services.Weighing.StartTicket(req, admin).TicketNr);
        });

        Check.Section("Editing, voiding and permissions");

        With(assets, "operators cannot edit or void completed tickets; admin can; voiding needs a reason and keeps the original text", w =>
        {
            UserAccount admin = w.CreateAdmin();
            UserAccount op = w.CreateOperator(admin);
            var open = w.Services.Weighing.StartTicket(First("AA 111", 38000), op);
            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 14000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat", Explanation = "first note" } }, op);
            var d = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat", Explanation = "changed" };
            Assert.Rule("err.admin_required_completed_edit", () => w.Services.Weighing.UpdateDetails(done.Id, d, op));
            Assert.Rule("err.admin_required_completed_void", () => w.Services.Weighing.VoidTicket(done.Id, "mistake", op));
            Assert.Rule("err.void_reason_required", () => w.Services.Weighing.VoidTicket(done.Id, "  ", admin));
            Assert.Rule("err.customer_required", () => w.Services.Weighing.UpdateDetails(done.Id, new TicketDetails { TruckType = TruckTypes.Isuzu, Material = "Wheat" }, admin));
            Assert.Equal("changed", w.Services.Weighing.UpdateDetails(done.Id, d, admin).Explanation ?? "");
            var voided = w.Services.Weighing.VoidTicket(done.Id, "wrong truck", admin);
            Assert.Equal(TicketStatus.Voided, voided.Status);
            Assert.Contains("changed", voided.Explanation ?? "");
            Assert.Contains("wrong truck", voided.Explanation ?? "");
            Assert.Rule("err.ticket_already_voided", () => w.Services.Weighing.VoidTicket(done.Id, "again", admin));
            Assert.Rule("err.ticket_voided_edit", () => w.Services.Weighing.UpdateDetails(done.Id, d, admin));
        });

        With(assets, "an open ticket can be voided by an operator and the truck may then weigh in again", w =>
        {
            UserAccount admin = w.CreateAdmin();
            UserAccount op = w.CreateOperator(admin);
            var open = w.Services.Weighing.StartTicket(First("AA 111", 38000), op);
            w.Services.Weighing.VoidTicket(open.Id, "left without loading", op);
            Assert.Equal(0, w.Services.Weighing.GetOpenTickets().Count);
            w.Services.Weighing.StartTicket(First("AA 111", 38100), op);
        });

        Check.Section("Receipts");

        With(assets, "a receipt is built only for a completed ticket, in the chosen language, with no fee and no barcode", w =>
        {
            UserAccount admin = w.CreateAdmin();
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 50m });

            var open = w.Services.Weighing.StartTicket(First("AA 111", 38250), admin);
            Assert.Rule("err.receipt_needs_completed", () => w.Services.Weighing.GetReceipt(open.Id, Localizer.English));
            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 14100, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat" } }, admin);
            Assert.Equal(50m, done.WeighingFeeEtb);   // the fee is still recorded for the reports

            ReceiptModel en = w.Services.Weighing.GetReceipt(done.Id, Localizer.English);
            ReceiptModel am = w.Services.Weighing.GetReceipt(done.Id, Localizer.Amharic);
            string all = Flatten(en) + Flatten(am);
            Assert.NotContains("barcode", all);
            Assert.NotContains("fee", all);
            Assert.NotContains("ክፍያ", all);   // fee in Amharic
            Assert.NotContains("ETB", all);
            Assert.NotContains("birr", all);
            Assert.Equal("Developed by Papi: +251924939752", en.DevelopedBy);
            Assert.Equal("t.me/bekaloo", en.TelegramLink);
            Assert.Equal(en.DevelopedBy, am.DevelopedBy);   // contact line is identical in both languages
            Assert.NotEqualText(en.DealerCaption, am.DealerCaption);
            Assert.Contains("24150", en.Net.Replace(",", "").Replace(" ", ""));
        });

        Check.Section("Time (Ethiopia, GMT+3, 12-hour)");

        Check.Run("company clock is UTC + 3 whatever the PC time zone is", () =>
        {
            DateTime before = DateTime.UtcNow.AddHours(3);
            DateTime now = new EthiopiaClock().Now;
            DateTime after = DateTime.UtcNow.AddHours(3);
            Assert.True(now >= before.AddSeconds(-1) && now <= after.AddSeconds(1), "clock is not UTC+3");
        });

        Check.Run("every date/time is written with 12-hour clock and AM/PM", () =>
        {
            var evening = new DateTime(2026, 11, 30, 21, 5, 9);
            var morning = new DateTime(2026, 11, 30, 0, 7, 0);
            var noon = new DateTime(2026, 11, 30, 12, 0, 0);
            Assert.Equal("30/11/2026 09:05 PM", TimeFormat.DateTime(evening));
            Assert.Equal("30/11/2026 12:07 AM", TimeFormat.DateTime(morning));
            Assert.Equal("30/11/2026 12:00 PM", TimeFormat.DateTime(noon));
            Assert.Equal("09:05 PM", TimeFormat.Time(evening));
            Assert.Equal("09:05:09 PM", TimeFormat.Clock(evening));
            Assert.Equal("", TimeFormat.DateTime((DateTime?)null));
            Assert.Equal("20261130_090509_PM", TimeFormat.FileStamp(evening));
        });

        With(assets, "tickets are stamped with the company clock (the test clock = 21:05)", w =>
        {
            UserAccount admin = w.CreateAdmin();
            var t = w.Services.Weighing.StartTicket(First("AA 111", 20000), admin);
            Assert.Equal(new DateTime(2026, 11, 30, 21, 5, 0), t.EnterDateTime);
            w.Clock.Advance(TimeSpan.FromMinutes(75));
            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = t.Id, SecondWeightKg = 9000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "A", Material = "B" } }, admin);
            Assert.Equal(new DateTime(2026, 11, 30, 22, 20, 0), done.ExitDateTime);
            ReceiptModel r = w.Services.Weighing.GetReceipt(done.Id, Localizer.English);
            Assert.Equal("30/11/2026 09:05 PM", r.Meta[1].Value);
            Assert.Equal("30/11/2026 10:20 PM", r.Meta[2].Value);
        });
    }

    static string Flatten(ReceiptModel m) =>
        string.Join("|", new[] { m.CompanyName, m.Location, m.TelLine, m.Weighing1, m.Weighing2, m.Net, m.DealerCaption, m.DriverCaption, m.DevelopedBy, m.TelegramLink }
            .Concat(m.Meta.Select(k => k.Key + "=" + k.Value)).Concat(m.Fields.Select(k => k.Key + "=" + k.Value)));

    static void With(string assets, string name, Action<TestWorld> body) =>
        Check.Run(name, () => { using var w = new TestWorld(assets); body(w); });
}

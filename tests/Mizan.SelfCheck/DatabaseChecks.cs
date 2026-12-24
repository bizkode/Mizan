using Mizan.Core.Domain;
using Mizan.Core.Services;
using Mizan.Data;
using Microsoft.Data.Sqlite;

namespace Mizan.SelfCheck;

/// <summary>The SQLite layer: clean installation, constraints and triggers that protect tickets, searching and totals.</summary>
static class DatabaseChecks
{
    public static void Run(string assets)
    {
        Check.Section("Database (real SQLite)");

        With(assets, "a new installation is clean: latest schema, company row only, no users, customers, trucks or tickets", w =>
        {
            Assert.Equal(Schema.LatestVersion, w.Store.SchemaVersion);
            foreach (string table in new[] { "users", "customers", "materials", "vehicles", "locations", "weighing_tickets" })
                Assert.Equal(0L, Scalar(w, "SELECT COUNT(*) FROM " + table), table + " must be empty");
            Assert.Equal(1L, Scalar(w, "SELECT COUNT(*) FROM company_settings"));
            Assert.Equal(1L, Scalar(w, "SELECT first_ticket_nr FROM company_settings"));
            Assert.True(w.Services.Auth.NeedsFirstRunSetup());
        });

        With(assets, "opening an existing database again keeps the data and does not run the set-up twice", w =>
        {
            UserAccount admin = w.CreateAdmin();
            w.Services.Weighing.StartTicket(Req("AA 111", 20000), admin);
            var again = SqliteStore.Open(w.Paths.DatabaseFile);
            Assert.Equal(Schema.LatestVersion, again.SchemaVersion);
            Assert.Equal(1L, again.Run(s => (long)s.Tickets.CountAll()));
        });

        Check.Run("upgrading a version 1 database keeps users and tickets, adds the new roles and backfills the 2nd operator", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "awb_check_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "old.db");
            try
            {
                // build a database exactly as the first release made it: migration 1 only
                using (var cn = new SqliteConnection("Data Source=" + file))
                {
                    cn.Open();
                    foreach (string sql in Schema.Migrations[0].Statements) Run(cn, sql);
                    Run(cn, "PRAGMA user_version = 1");
                    Run(cn, "UPDATE company_settings SET weighing_fee_cents = 7700");
                    Run(cn, "INSERT INTO users (username, full_name, role, password_hash) VALUES ('boss','Boss Person','ADMIN','x')");
                    Run(cn, "INSERT INTO users (username, full_name, role, password_hash) VALUES ('sara','Sara T','OPERATOR','x')");
                    Run(cn, "INSERT INTO vehicles (license_plate) VALUES ('AA 1')");
                    Run(cn, "INSERT INTO vehicles (license_plate) VALUES ('AA 2')");
                    Run(cn, @"INSERT INTO weighing_tickets (ticket_nr, vehicle_id, operator_id, license_plate_snapshot, customer_name_snapshot, material_name_snapshot,
                                  first_weight_kg, enter_datetime, second_weight_kg, net_weight_kg, exit_datetime, transaction_type, status)
                              VALUES (1, 1, 2, 'AA 1', 'Acme Mills', 'Wheat', 30000, '2026-11-01T08:00:00', 10000, 20000, '2026-11-01T08:30:00', 'INBOUND', 'COMPLETED')");
                    Run(cn, @"INSERT INTO weighing_tickets (ticket_nr, vehicle_id, operator_id, license_plate_snapshot, first_weight_kg, enter_datetime, status)
                              VALUES (2, 2, 2, 'AA 2', 31000, '2026-11-01T09:00:00', 'OPEN')");
                }

                SqliteStore upgraded = SqliteStore.Open(file);
                Assert.Equal(Schema.LatestVersion, upgraded.SchemaVersion);
                Assert.Equal(2L, upgraded.Run(s => (long)s.Users.GetAll(true).Count));
                var completed = upgraded.Run(s => s.Tickets.GetById(1))!;
                var open = upgraded.Run(s => s.Tickets.GetById(2))!;
                Assert.Equal(2, completed.SecondOperatorId);          // old completed tickets: the one operator did both weighings
                Assert.Equal("Sara T", completed.SecondOperatorName);
                Assert.True(open.SecondOperatorId == null, "an open ticket has no 2nd operator yet");

                // version 3: the fee depends on the truck type, and an updated installation keeps charging what it charged before
                Assert.True(completed.TruckType == null && open.TruckType == null, "old tickets have no truck type");
                var fees = upgraded.Run(s => s.Fees.GetAll());
                Assert.Equal(4, fees.Count);
                foreach (string type in TruckTypes.WithIcon) Assert.Equal(77m, fees[type]);
                Assert.Equal(77m, upgraded.Run(s => s.Company.Get().WeighingFeeEtb));
                // the activity log exists and is append-only
                upgraded.Run(s => s.Activity.Insert(new ActivityEntry { At = DateTime.Now, Username = "boss", FullName = "Boss", Role = "ADMIN", Action = ActivityActions.SignIn }));
                Assert.Throws("can never change", () => Run2(file, "UPDATE activity_log SET username = 'x'"));
                Assert.Throws("can never change", () => Run2(file, "DELETE FROM activity_log"));

                // the new roles are now accepted by the database
                upgraded.Run(s => s.Users.Insert(new UserAccount { Username = "ag", FullName = "Agent", Role = Roles.Agent, IsActive = true }, "hash", DateTime.Now));
                upgraded.Run(s => s.Users.Insert(new UserAccount { Username = "su", FullName = "Super", Role = Roles.SuperAdmin, IsActive = true }, "hash", DateTime.Now));
                Assert.Equal(4L, upgraded.Run(s => (long)s.Users.GetAll(true).Count));
                Assert.Throws("constraint", () => Run2(file, "INSERT INTO users (username, full_name, role, password_hash) VALUES ('bad','Bad','BOSS','x')"));
            }
            finally { try { Directory.Delete(folder, true); } catch { } }
        });

        With(assets, "the operator of the 2nd weighing is recorded and can never change", w =>
        {
            UserAccount admin = w.CreateAdmin();
            UserAccount op = w.CreateOperator(admin);
            var open = w.Services.Weighing.StartTicket(Req("AA 111", 38000), admin);
            var done = w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
            {
                TicketId = open.Id, SecondWeightKg = 14000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat" }
            }, op);
            Assert.Equal(op.Id, done.SecondOperatorId);
            Assert.Equal(admin.FullName, done.FirstOperatorName);
            Assert.Equal(op.FullName, done.SecondOperatorName);
            Assert.Equal(op.FullName, done.OperatorName);
            Assert.Throws("can never change", () => Exec(w, $"UPDATE weighing_tickets SET second_operator_id = {admin.Id} WHERE id = {done.Id}"));
        });

        With(assets, "the database refuses to delete a ticket", w =>
        {
            int id = CompletedTicket(w, "AA 111");
            Assert.Throws("cannot be deleted", () => Exec(w, "DELETE FROM weighing_tickets WHERE id = " + id));
        });

        With(assets, "the 1st weighing, ticket number, plate and operator can never change", w =>
        {
            int id = CompletedTicket(w, "AA 111");
            foreach (string set in new[] { "first_weight_kg = 5", "ticket_nr = 999", "license_plate_snapshot = 'ZZ'", "operator_id = 99", "first_is_manual = 1", "enter_datetime = '2020-01-01T00:00:00'" })
                Assert.Throws("can never change", () => Exec(w, $"UPDATE weighing_tickets SET {set} WHERE id = {id}"));
        });

        With(assets, "the 2nd weighing of a completed ticket can never change", w =>
        {
            int id = CompletedTicket(w, "AA 111");
            foreach (string set in new[] { "second_weight_kg = 5", "net_weight_kg = 5", "exit_datetime = '2020-01-01T00:00:00'", "second_is_manual = 1", "weighing_fee_cents = 7" })
                Assert.Throws("can never change", () => Exec(w, $"UPDATE weighing_tickets SET {set} WHERE id = {id}"));
        });

        With(assets, "a completed ticket cannot be re-opened and a voided ticket is read-only", w =>
        {
            int id = CompletedTicket(w, "AA 111");
            Assert.Throws("re-opened", () => Exec(w, $"UPDATE weighing_tickets SET status = 'OPEN' WHERE id = {id}"));
            Exec(w, $"UPDATE weighing_tickets SET status = 'VOIDED', explanation = 'test' WHERE id = {id}");
            Assert.Throws("read-only", () => Exec(w, $"UPDATE weighing_tickets SET explanation = 'x' WHERE id = {id}"));
        });

        With(assets, "voiding needs a reason, even straight in the database", w =>
        {
            int id = CompletedTicket(w, "AA 111");
            Assert.Throws("reason", () => Exec(w, $"UPDATE weighing_tickets SET status = 'VOIDED', explanation = NULL WHERE id = {id}"));
        });

        With(assets, "the database itself requires customer and material on completed and manual tickets", w =>
        {
            UserAccount admin = w.CreateAdmin();
            Exec(w, "INSERT INTO vehicles (license_plate) VALUES ('RAW 1')");
            string cols = "ticket_nr, vehicle_id, operator_id, license_plate_snapshot, first_weight_kg, enter_datetime";
            string vals = $"500, (SELECT id FROM vehicles WHERE license_plate = 'RAW 1'), {admin.Id}, 'RAW 1', 1000, '2026-11-30T10:00:00'";
            Assert.Throws("CHECK", () => Exec(w, $"INSERT INTO weighing_tickets ({cols}, first_is_manual) VALUES ({vals}, 1)"));
            Assert.Throws("CHECK", () => Exec(w, $"INSERT INTO weighing_tickets ({cols}, first_is_manual, customer_name_snapshot, material_name_snapshot) VALUES ({vals}, 1, '  ', 'Wheat')"));
            Assert.Throws("CHECK", () => Exec(w, $"INSERT INTO weighing_tickets ({cols}, status) VALUES ({vals}, 'COMPLETED')"));
            Exec(w, $"INSERT INTO weighing_tickets ({cols}, first_is_manual, customer_name_snapshot, material_name_snapshot) VALUES ({vals}, 1, 'Acme', 'Wheat')");
        });

        With(assets, "one open ticket per truck is enforced by the database", w =>
        {
            UserAccount admin = w.CreateAdmin();
            w.Services.Weighing.StartTicket(Req("AA 111", 20000), admin);
            string cols = "ticket_nr, vehicle_id, operator_id, license_plate_snapshot, first_weight_kg, enter_datetime";
            Assert.Throws("UNIQUE", () => Exec(w, $"INSERT INTO weighing_tickets ({cols}) VALUES (77, (SELECT id FROM vehicles WHERE license_plate = 'AA 111'), {admin.Id}, 'AA 111', 500, '2026-11-30T10:00:00')"));
        });

        With(assets, "ticket numbers never repeat, even after a void", w =>
        {
            UserAccount admin = w.CreateAdmin("boss", "secret1", 10);
            var a = w.Services.Weighing.StartTicket(Req("AA 111", 20000), admin);
            w.Services.Weighing.VoidTicket(a.Id, "test", admin);
            var b = w.Services.Weighing.StartTicket(Req("AA 111", 20000), admin);
            Assert.Equal(10, a.TicketNr);
            Assert.Equal(11, b.TicketNr);
        });

        With(assets, "the numbering start can only be changed while there are no tickets", w =>
        {
            UserAccount admin = w.CreateAdmin("boss", "secret1", 10);
            var cs = w.Services.Master.GetCompanySettings(); cs.FirstTicketNumber = 500;
            Assert.Equal(500, w.Services.Master.SaveCompanySettings(w.Agent, cs).FirstTicketNumber);
            Assert.Equal(500, w.Services.Weighing.StartTicket(Req("AA 111", 20000), admin).TicketNr);
            cs.FirstTicketNumber = 900;
            Assert.Equal(500, w.Services.Master.SaveCompanySettings(w.Agent, cs).FirstTicketNumber);
        });

        With(assets, "the weighing fee is stored in cents, copied to each completed ticket and summed in the reports", w =>
        {
            UserAccount admin = w.CreateAdmin();
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 12.5m });
            Assert.Equal(1250L, Scalar(w, "SELECT fee_cents FROM truck_fees WHERE truck_type = 'ISUZU'"));
            CompletedTicket(w, "AA 111");
            CompletedTicket(w, "BB 222");
            TicketSummary sum = w.Services.Weighing.Summarize(new TicketFilter());
            Assert.Equal(25m, sum.TotalFeeEtb);
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 99m });
            Assert.Equal(25m, w.Services.Weighing.Summarize(new TicketFilter()).TotalFeeEtb);   // old tickets keep their own fee
        });

        With(assets, "search and totals: plate (also trailer), customer, material, status, whole-day dates, limit", w =>
        {
            UserAccount admin = w.CreateAdmin();
            Make(w, admin, "AA 111", "Acme Mills", "Wheat", 38000, 14000, null);               // inbound 24000
            w.Clock.Advance(TimeSpan.FromDays(1));
            Make(w, admin, "BB 222", "Beta Foods", "Maize", 12000, 30000, "TR 9");             // outbound 18000, trailer TR 9
            w.Clock.Advance(TimeSpan.FromDays(1));
            var open = w.Services.Weighing.StartTicket(Req("CC 333", 20000), admin);           // stays open
            int voidId = Make(w, admin, "DD 444", "Acme Mills", "Wheat", 40000, 10000, null);
            w.Services.Weighing.VoidTicket(voidId, "wrong", admin);

            Assert.Equal(4, w.Services.Weighing.Search(new TicketFilter()).Count);
            Assert.Equal(1, w.Services.Weighing.Search(new TicketFilter { LicensePlate = "BB 2" }).Count);
            Assert.Equal(1, w.Services.Weighing.Search(new TicketFilter { LicensePlate = "tr 9" }).Count);   // trailer plate
            Assert.Equal(3, w.Services.Weighing.Search(new TicketFilter { Customer = "acme" }).Count);   // AA 111, the open CC 333 and the voided DD 444
            Assert.Equal(1, w.Services.Weighing.Search(new TicketFilter { Material = "maize" }).Count);
            Assert.Equal(1, w.Services.Weighing.Search(new TicketFilter { Statuses = new() { TicketStatus.Open } }).Count);
            Assert.Equal(2, w.Services.Weighing.Search(new TicketFilter { Statuses = new() { TicketStatus.Completed } }).Count);
            Assert.Equal(2, w.Services.Weighing.Search(new TicketFilter { Limit = 2 }).Count);
            Assert.Equal(1, w.Services.Weighing.Search(new TicketFilter { TicketNrText = open.TicketNr.ToString() }).Count);

            DateTime day1 = new DateTime(2026, 11, 30);
            Assert.Equal(1, w.Services.Weighing.Search(new TicketFilter { EnterFrom = day1, EnterTo = day1 }).Count);   // 21:05 is inside the whole day
            Assert.Equal(2, w.Services.Weighing.Search(new TicketFilter { EnterFrom = day1, EnterTo = day1.AddDays(1) }).Count);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter { EnterFrom = day1.AddDays(10) }).Count);

            TicketSummary all = w.Services.Weighing.Summarize(new TicketFilter());
            Assert.Equal(4, all.TicketCount);
            Assert.Equal(2, all.CompletedCount);
            Assert.Equal(1, all.VoidedCount);
            Assert.Equal(1, all.OpenCount);
            Assert.Near(42000, all.TotalNetKg);          // voided and open never count
            Assert.Near(24000, all.InboundNetKg);
            Assert.Near(18000, all.OutboundNetKg);
            Assert.Equal(1, w.Services.Weighing.Summarize(new TicketFilter { Customer = "Beta" }).CompletedCount);
        });

        With(assets, "search text is safe: wildcard characters and quotes are treated as plain text", w =>
        {
            UserAccount admin = w.CreateAdmin();
            Make(w, admin, "AA 111", "Acme Mills", "Wheat", 38000, 14000, null);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter { Customer = "%" }).Count);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter { Customer = "_cme" }).Count);
            Assert.Equal(0, w.Services.Weighing.Search(new TicketFilter { Customer = "'; DROP TABLE weighing_tickets; --" }).Count);
            Assert.Equal(1L, Scalar(w, "SELECT COUNT(*) FROM weighing_tickets"));
        });

        With(assets, "a truck's usual customer and last tare are remembered; used trucks and places cannot be deleted", w =>
        {
            UserAccount admin = w.CreateAdmin();
            var open = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "AA 111", FirstWeightKg = 38000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat", ComeFrom = "Adama" } }, admin);
            w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = open.Id, SecondWeightKg = 14000, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat", ComeFrom = "Adama" } }, admin);
            Vehicle v = w.Services.Master.GetVehicles().Single();
            Assert.Near(14000, v.LastKnownTareKg!.Value);
            Assert.Rule("err.vehicle_has_tickets", () => w.Services.Master.DeleteVehicle(admin, v.Id));
            Assert.Rule("err.location_has_tickets", () => w.Services.Master.DeleteLocation(admin, w.Services.Master.GetLocations().Single().Id));
            Assert.Rule("err.customer_exists", () => w.Services.Master.SaveCustomer(admin, new Customer { Name = "ACME MILLS" }));
        });

        With(assets, "backup writes a complete, readable copy of the live database", w =>
        {
            UserAccount admin = w.CreateAdmin();
            CompletedTicket(w, "AA 111");
            string copy = Path.Combine(w.Folder, "backup", "copy.db");
            w.Store.BackupTo(copy);
            var other = SqliteStore.Open(copy);
            Assert.Equal(1L, other.Run(s => (long)s.Tickets.CountAll()));
            Assert.Equal(3L, other.Run(s => (long)s.Users.Count()));   // Agent, Super-Admin, Admin (see CreateAdmin)
        });

        With(assets, "a failed save rolls back everything it started", w =>
        {
            UserAccount admin = w.CreateAdmin();
            try
            {
                w.Store.Run(s => { s.Locations.Insert("Half done"); throw new InvalidOperationException("boom"); });
            }
            catch (InvalidOperationException) { }
            Assert.Equal(0L, Scalar(w, "SELECT COUNT(*) FROM locations"));
        });
    }

    // ------------------------------------------------------------------ helpers
    static NewTicketRequest Req(string plate, double kg) => new()
    {
        Plate = plate, FirstWeightKg = kg, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat" }
    };

    static int CompletedTicket(TestWorld w, string plate)
    {
        UserAccount admin = w.Services.Master.GetUsers(true).FirstOrDefault(u => u.IsAdmin) ?? w.CreateAdmin();
        return Make(w, admin, plate, "Acme Mills", "Wheat", 38000, 14000, null);
    }

    static int Make(TestWorld w, UserAccount user, string plate, string customer, string material, double first, double second, string? trailer)
    {
        var open = w.Services.Weighing.StartTicket(new NewTicketRequest
        {
            Plate = plate, FirstWeightKg = first, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = customer, Material = material, TrailerPlate = trailer }
        }, user);
        return w.Services.Weighing.CompleteTicket(new CompleteTicketRequest
        {
            TicketId = open.Id, SecondWeightKg = second, Details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = customer, Material = material, TrailerPlate = trailer }
        }, user).Id;
    }

    static void Exec(TestWorld w, string sql)
    {
        using var cn = new SqliteConnection("Data Source=" + w.Paths.DatabaseFile);
        cn.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON";
        cmd.ExecuteNonQuery();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    static void Run(SqliteConnection cn, string sql)
    {
        using var cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    static void Run2(string file, string sql)
    {
        using var cn = new SqliteConnection("Data Source=" + file);
        cn.Open();
        Run(cn, sql);
    }

    static long Scalar(TestWorld w, string sql)
    {
        using var cn = new SqliteConnection("Data Source=" + w.Paths.DatabaseFile);
        cn.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    static void With(string assets, string name, Action<TestWorld> body) =>
        Check.Run(name, () => { using var w = new TestWorld(assets); body(w); });
}

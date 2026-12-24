using System.Collections.Specialized;
using System.Diagnostics;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Reports;
using Mizan.Core.Services;
using Mizan.ViewModels.Infrastructure;
using Mizan.ViewModels.Shell;

namespace Mizan.SelfCheck;

/// <summary>
/// Speed and responsiveness. First the mechanisms (one change notice per list refresh, searches that run in the background and never
/// show an outdated answer, status filters that return exactly the right tickets), then a database of years: 150,000 completed tickets
/// and 60,000 activity lines. Each time has a budget several times what a normal PC needs, so a check only fails when something really
/// became slow, never because the computer was busy.
/// AWB_PERF_REPORT=1 prints the measured times; AWB_PERF_TICKETS=20000 uses a smaller database for a quick run.
/// </summary>
static class PerformanceChecks
{
    static readonly int TicketCount = int.TryParse(Environment.GetEnvironmentVariable("AWB_PERF_TICKETS"), out int n) && n >= 1000 ? n : 150_000;
    static readonly int LogCount = TicketCount * 2 / 5;
    static readonly bool Report = Environment.GetEnvironmentVariable("AWB_PERF_REPORT") == "1";

    public static void Run(string assets)
    {
        Check.Section("Responsiveness");

        Check.Run("lists refresh with ONE change notice (a table redraws once, not once per row)", () =>
        {
            var list = new BulkObservableCollection<int>(new[] { 1, 2 });
            var kinds = new List<NotifyCollectionChangedAction>();
            list.CollectionChanged += (_, e) => kinds.Add(e.Action);
            list.ReplaceAll(Enumerable.Range(10, 500));
            Assert.Equal(500, list.Count);
            Assert.Equal(1, kinds.Count);
            Assert.True(kinds[0] == NotifyCollectionChangedAction.Reset, "a replaced list is announced as reset");
            list.Add(1);
            Assert.Equal(501, list.Count);
            Assert.True(kinds[1] == NotifyCollectionChangedAction.Add, "a single added item is still announced as an add (a table keeps its scroll position)");
            list.Empty();
            list.Empty();
            Assert.Equal(0, list.Count);
            Assert.Equal(3, kinds.Count);                       // the second Empty() had nothing to do
        });

        Check.Run("status filters return exactly the right tickets, whatever the combination", () =>
        {
            using var w = new TestWorld(assets);
            UserAccount admin = w.CreateAdmin(); w.Session.SignIn(admin);
            Done(w, admin, "AA 1"); Done(w, admin, "AA 2");
            w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "OO 1", FirstWeightKg = 20000 }, admin);
            w.Services.Weighing.VoidTicket(Done(w, admin, "VV 1"), "wrong plate", admin);

            int Count(params string[] statuses) => w.Services.Weighing.Search(new TicketFilter { Statuses = statuses.ToList() }).Count;
            Assert.Equal(1, Count(TicketStatus.Open));
            Assert.Equal(2, Count(TicketStatus.Completed));
            Assert.Equal(1, Count(TicketStatus.Voided));
            Assert.Equal(3, Count(TicketStatus.Open, TicketStatus.Completed));
            Assert.Equal(3, Count(TicketStatus.Completed, TicketStatus.Voided));
            Assert.Equal(2, Count(TicketStatus.Open, TicketStatus.Voided));
            Assert.Equal(4, Count(TicketStatus.Open, TicketStatus.Completed, TicketStatus.Voided));
            Assert.Equal(2, Count(TicketStatus.Completed, TicketStatus.Completed));   // the same status twice is still one status
            Assert.Equal(0, Count("NONE"));                                            // every box unticked
            Assert.Equal(4, w.Services.Weighing.Search(new TicketFilter()).Count);
            // the totals use the same rule as the list
            var sum = w.Services.Weighing.Summarize(new TicketFilter { Statuses = new() { TicketStatus.Open, TicketStatus.Completed } });
            Assert.Equal(3, sum.TicketCount);
            Assert.Equal(2, sum.CompletedCount);
        });

        Check.Run("Reports: the search reads in the background, the list stays until the answer comes, the newest search wins", () =>
        {
            using var w = new TestWorld(assets);
            UserAccount admin = w.CreateAdmin(); w.Session.SignIn(admin);
            Done(w, admin, "AA 1"); Done(w, admin, "AA 2"); Done(w, admin, "BB 3");
            var h = new ShellViewModel(w.Session).History;
            h.Load();
            Assert.Equal(3, h.Tickets.Count);

            var later = new DeferredBackground();
            w.Background.Inner = later;
            h.Plate = "AA"; h.Search();                          // request 0
            h.Plate = "BB"; h.Search();                          // request 1: made after, so it is the one that counts
            Assert.Equal(2, later.Pending.Count);
            Assert.Equal(3, h.Tickets.Count);                    // nothing is thrown away while the database is being read

            later.Release(1);
            Assert.Equal(1, h.Tickets.Count);
            Assert.Equal("BB 3", h.Tickets[0].Plate);
            later.Release(0);                                    // the older, slower answer arrives last ...
            Assert.Equal(1, h.Tickets.Count);                    // ... and is ignored
            Assert.Equal("BB 3", h.Tickets[0].Plate);
            Assert.Equal("1", h.KpiTickets);

            // an answer that comes back after a newer search started cannot show its error either
            h.Plate = ""; h.Search();                            // request 2
            h.Plate = "AA"; h.Search();                          // request 3
            later.Release(3);
            Assert.Equal(2, h.Tickets.Count);
            later.Release(2);
            Assert.Equal(2, h.Tickets.Count);
            Assert.True(!h.Message.IsError && !h.Message.IsSuccess, "no message: " + h.Message.Text);
        });

        Check.Run("the weighing screen's data (open tickets, lists, fees) comes from one read and is complete", () =>
        {
            using var w = new TestWorld(assets);
            UserAccount admin = w.CreateAdmin(); w.Session.SignIn(admin);
            w.Services.Master.SaveCustomer(admin, new Customer { Name = "Acme Mills" });
            w.Services.Master.SaveMaterial(admin, new Material { Name = "Wheat" });
            w.Services.Master.SaveLocation(admin, new Location { Name = "Adama" });
            w.Services.Master.SaveVehicle(admin, new Vehicle { LicensePlate = "AA 1" });
            w.Services.Master.SaveFees(admin, new Dictionary<string, decimal> { [TruckTypes.Isuzu] = 150m });
            w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = "AA 1", FirstWeightKg = 20000 }, admin);

            WeighingScreenData data = w.Services.Weighing.GetScreenData();
            Assert.Equal(1, data.OpenTickets.Count);
            Assert.Equal("Acme Mills", data.Customers.Single());
            Assert.Equal("Wheat", data.Materials.Single());
            Assert.Equal("Adama", data.Locations.Single());
            Assert.Equal("AA 1", data.Plates.Single());
            Assert.Equal(150m, data.Fees.For(TruckTypes.Isuzu));
            Assert.Equal(w.Services.Master.GetFeeSchedule().For(TruckTypes.Other), data.Fees.For(TruckTypes.Other));
        });

        Check.Run("exporting a search to CSV streams it from the database and matches what the list shows", () =>
        {
            using var w = new TestWorld(assets);
            UserAccount admin = w.CreateAdmin(); w.Session.SignIn(admin);
            for (int i = 1; i <= 7; i++) Done(w, admin, "AA " + i);
            string csv = Path.Combine(w.Folder, "stream.csv");
            int written = w.Services.Weighing.ExportCsv(csv, new TicketFilter { LicensePlate = "AA 1" }, Localizer.English, detailed: false);
            Assert.Equal(1, written);
            Assert.Equal(2, File.ReadAllLines(csv).Length);                            // header + one row
            written = w.Services.Weighing.ExportCsv(csv, new TicketFilter(), Localizer.English, detailed: true);
            Assert.Equal(7, written);
            Assert.Equal(8, File.ReadAllLines(csv).Length);
            Assert.Contains("AA 7", File.ReadAllText(csv));
        });

        Check.Section("Speed with a large database (" + TicketCount.ToString("N0") + " tickets)");

        Check.Run("searches, totals, lookups, log pages and exports stay fast on years of data", () =>
        {
            Localizer.Instance.Language = AppLanguage.English;
            using var w = new TestWorld(assets);
            UserAccount admin = w.CreateAdmin();
            UserAccount agent = w.Agent;
            var seed = Stopwatch.StartNew();
            Seed(w, admin, TicketCount, LogCount);
            Print("seeding", seed.ElapsedMilliseconds);

            var weighing = w.Services.Weighing;

            // the Reports screen: a search with the 500-line list and the totals, read together
            var all = new TicketFilter();
            Time("list+totals, no filter", 600, () => weighing.SearchWithSummary(all, 500));
            var (rows, sum) = weighing.SearchWithSummary(all, 500);
            Assert.Equal(500, rows.Count);
            Assert.Equal(TicketCount, sum.TicketCount);
            Assert.True(rows[0].TicketNr > rows[1].TicketNr, "newest first");

            Time("list+totals, a plate", 600, () => weighing.SearchWithSummary(new TicketFilter { LicensePlate = "AA 1234" }, 500));
            Time("list+totals, customer text", 600, () => weighing.SearchWithSummary(new TicketFilter { Customer = "Customer 17" }, 500));
            var month = new TicketFilter { EnterFrom = new DateTime(2019, 1, 1), EnterTo = new DateTime(2019, 1, 31) };   // the first month of the seed
            Time("list+totals, one month", 600, () => weighing.SearchWithSummary(month, 500));
            Assert.True(weighing.SearchWithSummary(month, 500).Summary.TicketCount >= Math.Min(TicketCount, 2900), "the month holds its tickets");

            // every status filter must stay quick: one status, "all but one", and the plain three
            var completed = new TicketFilter { Statuses = new List<string> { TicketStatus.Completed } };
            Time("list+totals, completed only", 600, () => weighing.SearchWithSummary(completed, 500));
            Assert.Equal(TicketCount, weighing.SearchWithSummary(completed, 500).Summary.TicketCount);
            Time("list+totals, open + completed", 600, () => weighing.SearchWithSummary(new TicketFilter { Statuses = new List<string> { TicketStatus.Open, TicketStatus.Completed } }, 500));
            Time("list+totals, voided only", 600, () => weighing.SearchWithSummary(new TicketFilter { Statuses = new List<string> { TicketStatus.Voided } }, 500));

            // the weighing screen
            Time("open tickets", 100, () => weighing.GetOpenTickets());
            Time("plate lookup", 100, () => w.Services.Master.FindVehicle("aa 1234"));
            Time("fee schedule", 100, () => w.Services.Master.GetFeeSchedule());

            // the activity log: first page and the count, next page
            Time("activity first page + count", 600, () => w.Services.Activity.Search(agent, new ActivityFilter()));
            ActivityPage page = w.Services.Activity.Search(agent, new ActivityFilter());
            Assert.Equal(ActivityViewModelPage, page.Entries.Count);
            Time("activity next page", 200, () => w.Services.Activity.Search(agent, new ActivityFilter { BeforeId = page.Entries.Last().Id, WithTotal = false }));
            Time("activity text search", 800, () => w.Services.Activity.Search(agent, new ActivityFilter { Text = "Customer 17" }));

            // exports of everything
            string csv = Path.Combine(w.Folder, "big.csv");
            int written = 0;
            Time("CSV of every ticket (streamed)", 3000, () => written = weighing.ExportCsv(csv, new TicketFilter(), Localizer.English, detailed: true));
            Assert.Equal(TicketCount, written);
            Assert.True(new FileInfo(csv).Length > 1_000_000);
            Time("PDF/old way: load every ticket", 3000, () => weighing.Search(new TicketFilter()));
        });
    }

    const int ActivityViewModelPage = 100;

    /// <summary>A ticket taken through both weighings; returns its id.</summary>
    static int Done(TestWorld w, UserAccount user, string plate)
    {
        var details = new TicketDetails { TruckType = TruckTypes.Isuzu, Customer = "Acme Mills", Material = "Wheat" };
        var t = w.Services.Weighing.StartTicket(new NewTicketRequest { Plate = plate, FirstWeightKg = 30000, Details = details }, user);
        w.Services.Weighing.CompleteTicket(new CompleteTicketRequest { TicketId = t.Id, SecondWeightKg = 12000, Details = details }, user);
        return t.Id;
    }

    static void Time(string what, int budgetMs, Action work)
    {
        work();                                                  // the first run warms the JIT and the file cache
        var sw = Stopwatch.StartNew();
        work();
        sw.Stop();
        Print(what, sw.ElapsedMilliseconds);
        Assert.True(sw.ElapsedMilliseconds <= budgetMs, what + " took " + sw.ElapsedMilliseconds + " ms (budget " + budgetMs + " ms)");
    }

    static void Time<T>(string what, int budgetMs, Func<T> work) => Time(what, budgetMs, () => { work(); });

    static void Print(string what, long ms)
    {
        if (Report) Console.WriteLine("        {0,-34} {1,6} ms", what, ms);
    }

    /// <summary>Fills the database the way years of use would, directly through the repositories in one transaction.</summary>
    static void Seed(TestWorld w, UserAccount admin, int tickets, int logLines)
    {
        var rnd = new Random(20240601);
        string[] customers = Enumerable.Range(1, 60).Select(i => "Customer " + i).ToArray();
        string[] materials = { "Wheat", "Maize", "Teff", "Sugar", "Flour", "Bran", "Salt", "Oil", "Rice", "Barley", "Pasta", "Fuel" };
        string[] trucks = TruckTypes.All.ToArray();
        DateTime start = new DateTime(2019, 1, 1, 6, 0, 0);   // one truck every 15 minutes: 150,000 tickets are about four years

        w.Store.Run(s =>
        {
            var vehicleIds = new int[600];
            var plates = new string[600];
            for (int i = 0; i < vehicleIds.Length; i++)
            {
                plates[i] = "AA " + (1000 + i);
                vehicleIds[i] = s.Vehicles.Insert(new Vehicle { LicensePlate = plates[i] }, start);
            }
            for (int i = 0; i < tickets; i++)
            {
                int v = rnd.Next(vehicleIds.Length);
                DateTime enter = start.AddMinutes(i * 15.0);
                double w1 = 12000 + rnd.Next(30000), w2 = 8000 + rnd.Next(12000);
                var t = new WeighingTicket
                {
                    VehicleId = vehicleIds[v], OperatorId = admin.Id, LicensePlateSnapshot = plates[v],
                    CustomerNameSnapshot = customers[rnd.Next(customers.Length)], MaterialNameSnapshot = materials[rnd.Next(materials.Length)],
                    TruckType = trucks[rnd.Next(trucks.Length)], FirstWeightKg = w1, EnterDateTime = enter,
                    ComeFromText = "Adama", GoFromText = "Addis Ababa", Explanation = i % 17 == 0 ? "checked twice" : null,
                    RawSerialPayload = "1 | 02 +0" + ((int)w1).ToString().PadLeft(8, '0') + " kg ST GS"
                };
                s.Tickets.Insert(t, enter);
                s.Tickets.Complete(t.Id, new TicketCompletion
                {
                    SecondWeightKg = w2, ExitDateTime = enter.AddMinutes(20), NetWeightKg = Math.Abs(w1 - w2),
                    WeighingFeeEtb = 100m, TransactionType = w1 > w2 ? TransactionTypes.Inbound : TransactionTypes.Outbound,
                    SecondOperatorId = admin.Id, Now = enter.AddMinutes(20)
                });
            }
            for (int i = 0; i < logLines; i++)
            {
                s.Activity.Insert(new ActivityEntry
                {
                    At = start.AddMinutes(i * 40.0), UserId = admin.Id, Username = admin.Username, FullName = admin.FullName, Role = admin.Role,
                    Action = i % 3 == 0 ? ActivityActions.CustomerUpdated : ActivityActions.FeeChanged, Subject = "Customer " + (i % 60),
                    Args = i % 3 == 0 ? Array.Empty<string>() : new[] { "100.00", "120.00" }
                });
            }
        });
    }
}

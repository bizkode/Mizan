using Mizan.Core.Abstractions;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Receipts;

namespace Mizan.Core.Services;

/// <summary>Everything the weighing screen shows besides the live weight, read in one go (see <see cref="WeighingService.GetScreenData"/>).</summary>
public sealed class WeighingScreenData
{
    public List<WeighingTicket> OpenTickets { get; init; } = new();
    public List<string> Customers { get; init; } = new();
    public List<string> Materials { get; init; } = new();
    public List<string> Locations { get; init; } = new();
    public List<string> Plates { get; init; } = new();
    public FeeSchedule Fees { get; init; } = new(new Dictionary<string, decimal>());
}

/// <summary>The non-weight details of a ticket (what the operator types in the form).</summary>
public sealed class TicketDetails
{
    public string? TrailerPlate { get; set; }
    public string? Customer { get; set; }
    public string? Material { get; set; }
    public string? ComeFrom { get; set; }
    public string? GoFrom { get; set; }
    public string? Explanation { get; set; }
    /// <summary>
    /// One of <see cref="TruckTypes"/>; the type decides the weighing fee. Empty means "leave the ticket's type as it is"
    /// (it is required before the ticket can be completed).
    /// </summary>
    public string? TruckType { get; set; }
}

/// <summary>What the operator entered for the 1st weighing (truck entry).</summary>
public sealed class NewTicketRequest
{
    public string? Plate { get; set; }
    public TicketDetails Details { get; set; } = new();

    public double FirstWeightKg { get; set; }
    public long? FirstAlibiNr { get; set; }
    public string? FirstRaw { get; set; }          // last raw serial line behind the capture (audit); null for manual
    public bool FirstIsManual { get; set; }        // typed by hand instead of captured from the scale

    /// <summary>
    /// Manual entry only: the 2nd weight typed in the same step. Then the ticket is created already COMPLETED.
    /// Each weight is entered exactly once and can never be changed afterwards.
    /// </summary>
    public double? SecondWeightKg { get; set; }
    public long? SecondAlibiNr { get; set; }
    public bool SecondIsManual { get; set; }
}

/// <summary>What the operator entered for the 2nd weighing (truck exit).</summary>
public sealed class CompleteTicketRequest
{
    public int TicketId { get; set; }
    public TicketDetails Details { get; set; } = new();

    public double SecondWeightKg { get; set; }
    public long? SecondAlibiNr { get; set; }
    public string? SecondRaw { get; set; }
    public bool SecondIsManual { get; set; }
}

/// <summary>
/// The two-pass weighbridge workflow: 1st weighing (entry) -> OPEN -> 2nd weighing (exit) -> COMPLETED,
/// plus detail edits and audit-safe voiding. No UI and no serial code in here.
///
/// Rules worth knowing:
///  * customer name, material and truck type may not be empty at the 2nd weighing; customer and material not for a typed weight either;
///  * the weighing fee is the fee of the ticket's truck type at the 2nd weighing, and never changes afterwards;
///  * truck types and their fees are a paid feature: while it is locked the type is ignored and never required, and every ticket
///    pays the company's standard fee - weighing itself never stops;
///  * any signed-in user (operator or admin) may type weights by hand; each weight is entered once;
///  * a completed ticket can only be edited / voided by an admin; a ticket is never deleted.
/// </summary>
public sealed class WeighingService
{
    readonly IStore store;
    readonly IClock clock;
    readonly Func<bool> truckFeesUnlocked;

    /// <param name="truckFeesUnlocked">Asks the licence whether truck types and fees may be used now (null: always).</param>
    public WeighingService(IStore store, IClock clock, Func<bool>? truckFeesUnlocked = null)
    {
        this.store = store;
        this.clock = clock;
        this.truckFeesUnlocked = truckFeesUnlocked ?? (() => true);
    }

    /// <summary>False while the paid "truck types and fees" feature is locked.</summary>
    bool TruckFeesOn => truckFeesUnlocked();

    // ---- 1st weighing -------------------------------------------------------
    public WeighingTicket StartTicket(NewTicketRequest req, UserAccount? user)
    {
        RequireActive(user);
        string? plate = TextUtil.Plate(req.Plate);
        if (plate == null) throw new BusinessRuleException("err.plate_required");
        if (!(req.FirstWeightKg > 0)) throw new BusinessRuleException("err.first_weight_invalid");

        bool combined = req.SecondWeightKg.HasValue;
        bool anyManual = req.FirstIsManual || req.SecondIsManual;
        string? customerName = TextUtil.Clean(req.Details.Customer);
        string? materialName = TextUtil.Clean(req.Details.Material);

        string? truck = ReadTruckType(req.Details.TruckType);
        if (anyManual) RequireCustomerAndMaterial(customerName, materialName);

        if (combined)
        {
            if (truck == null && TruckFeesOn) throw new BusinessRuleException("err.truck_type_required");
            if (!req.FirstIsManual || !req.SecondIsManual) throw new BusinessRuleException("err.combined_needs_manual");
            if (!(req.SecondWeightKg!.Value > 0)) throw new BusinessRuleException("err.second_weight_invalid");
            if (SameWeight(req.SecondWeightKg.Value, req.FirstWeightKg))
                throw new BusinessRuleException("err.weights_equal", TextUtil.Kg(req.SecondWeightKg.Value));
        }

        return store.Run(s =>
        {
            DateTime now = clock.Now;

            Vehicle? v = s.Vehicles.FindByPlate(plate);
            if (v == null)
            {
                v = new Vehicle { LicensePlate = plate };
                v.Id = s.Vehicles.Insert(v, now);
            }

            WeighingTicket? inside = s.Tickets.GetOpenByVehicle(v.Id);
            if (inside != null) throw new BusinessRuleException("err.truck_inside", plate, inside.TicketNr);

            Customer? c = ResolveCustomer(s, customerName, now);
            Material? m = ResolveMaterial(s, materialName, now);
            Location? from = ResolveLocation(s, req.Details.ComeFrom);
            Location? to = ResolveLocation(s, req.Details.GoFrom);

            var t = new WeighingTicket
            {
                VehicleId = v.Id,
                OperatorId = user!.Id,
                CustomerId = c?.Id, CustomerNameSnapshot = c?.Name,
                MaterialId = m?.Id, MaterialNameSnapshot = m?.Name,
                ComeFromId = from?.Id, ComeFromText = from?.Name,
                GoFromId = to?.Id, GoFromText = to?.Name,
                LicensePlateSnapshot = plate,
                TrailerPlateSnapshot = TextUtil.Plate(req.Details.TrailerPlate),
                Explanation = TextUtil.Clean(req.Details.Explanation),
                TruckType = truck,
                FirstWeightKg = req.FirstWeightKg,
                FirstAlibiNr = req.FirstAlibiNr,
                FirstIsManual = req.FirstIsManual,
                EnterDateTime = now,
                RawSerialPayload = RawFor("1", req.FirstRaw, req.FirstIsManual, user)
            };
            s.Tickets.Insert(t, now);

            if (combined)
            {
                CompleteInside(s, t, req.SecondWeightKg!.Value, req.SecondAlibiNr, true, null, user, now);
            }
            return s.Tickets.GetById(t.Id)!;
        });
    }

    // ---- 2nd weighing -------------------------------------------------------
    public WeighingTicket CompleteTicket(CompleteTicketRequest req, UserAccount? user)
    {
        RequireActive(user);
        if (!(req.SecondWeightKg > 0)) throw new BusinessRuleException("err.second_weight_invalid");
        string? customerName = TextUtil.Clean(req.Details.Customer);
        string? materialName = TextUtil.Clean(req.Details.Material);
        RequireCustomerAndMaterial(customerName, materialName);
        ReadTruckType(req.Details.TruckType);   // refuses an unknown type before anything is touched

        return store.Run(s =>
        {
            WeighingTicket t = s.Tickets.GetById(req.TicketId) ?? throw new BusinessRuleException("err.ticket_not_found");
            if (t.Status != TicketStatus.Open)
                throw new BusinessRuleException("err.ticket_not_open", t.TicketNr, t.Status);
            if (SameWeight(req.SecondWeightKg, t.FirstWeightKg))
                throw new BusinessRuleException("err.weights_equal", TextUtil.Kg(req.SecondWeightKg));

            DateTime now = clock.Now;

            // keep any edits made to trailer / customer / material / ... while the truck stood on the scale
            ApplyDetails(s, t, req.Details, now, updateTrailer: true);
            if (t.TruckType == null && TruckFeesOn) throw new BusinessRuleException("err.truck_type_required");
            if (!s.Tickets.UpdateMetadata(t, now)) throw new BusinessRuleException("err.ticket_update_failed");

            CompleteInside(s, t, req.SecondWeightKg, req.SecondAlibiNr, req.SecondIsManual, req.SecondRaw, user!, now);
            return s.Tickets.GetById(t.Id)!;
        });
    }

    /// <summary>Writes the 2nd weighing for a ticket that is OPEN (shared by the normal and the manual one-step path).</summary>
    void CompleteInside(IStoreSession s, WeighingTicket t, double secondKg, long? alibi, bool manual, string? raw,
                        UserAccount user, DateTime now)
    {
        double net = Math.Round(Math.Abs(secondKg - t.FirstWeightKg), 3);
        string type = secondKg > t.FirstWeightKg ? TransactionTypes.Outbound : TransactionTypes.Inbound;
        decimal fee = FeeFor(s, t.TruckType);

        string? payload = t.RawSerialPayload;
        string? part2 = RawFor("2", raw, manual, user);
        if (part2 != null) payload = (string.IsNullOrEmpty(payload) ? "" : payload + " | ") + part2;

        var done = new TicketCompletion
        {
            SecondWeightKg = secondKg, SecondAlibiNr = alibi, SecondIsManual = manual,
            ExitDateTime = now, NetWeightKg = net, WeighingFeeEtb = fee, TransactionType = type,
            RawPayload = payload, SecondOperatorId = user.Id, Now = now
        };
        if (!s.Tickets.Complete(t.Id, done))
            throw new BusinessRuleException("err.ticket_changed", t.TicketNr);
        s.Vehicles.UpdateTare(t.VehicleId, Math.Min(t.FirstWeightKg, secondKg));
    }

    // ---- edit non-weight details --------------------------------------------
    public WeighingTicket UpdateDetails(int ticketId, TicketDetails details, UserAccount? user)
    {
        RequireActive(user);
        return store.Run(s =>
        {
            WeighingTicket t = s.Tickets.GetById(ticketId) ?? throw new BusinessRuleException("err.ticket_not_found");
            if (t.Status == TicketStatus.Voided) throw new BusinessRuleException("err.ticket_voided_edit");
            if (t.Status == TicketStatus.Completed && !user!.IsAdmin) throw new BusinessRuleException("err.admin_required_completed_edit");

            // customer + material stay mandatory once the ticket is completed or holds a hand-typed weight
            if (t.Status == TicketStatus.Completed || t.IsManual)
                RequireCustomerAndMaterial(TextUtil.Clean(details.Customer), TextUtil.Clean(details.Material));

            DateTime now = clock.Now;
            ApplyDetails(s, t, details, now, updateTrailer: true);
            if (!s.Tickets.UpdateMetadata(t, now)) throw new BusinessRuleException("err.ticket_update_failed");
            ActivityLog.Write(s, now, user, ActivityActions.TicketEdited, t.TicketNr.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return s.Tickets.GetById(t.Id)!;
        });
    }

    // ---- void (the only way a ticket ever "goes away") ----------------------
    public WeighingTicket VoidTicket(int ticketId, string? reason, UserAccount? user)
    {
        RequireActive(user);
        string? why = TextUtil.Clean(reason);
        if (why == null) throw new BusinessRuleException("err.void_reason_required");

        return store.Run(s =>
        {
            WeighingTicket t = s.Tickets.GetById(ticketId) ?? throw new BusinessRuleException("err.ticket_not_found");
            if (t.Status == TicketStatus.Voided) throw new BusinessRuleException("err.ticket_already_voided", t.TicketNr);
            if (t.Status == TicketStatus.Completed && !user!.IsAdmin) throw new BusinessRuleException("err.admin_required_completed_void");

            DateTime now = clock.Now;
            string stamp = "VOID [" + now.ToString("yyyy-MM-dd hh:mm tt", System.Globalization.CultureInfo.InvariantCulture) + " " + user!.Username + "]: " + why;
            string explanation = string.IsNullOrEmpty(t.Explanation) ? stamp : t.Explanation + " | " + stamp;   // original text is kept

            if (!s.Tickets.Void(t.Id, explanation, now)) throw new BusinessRuleException("err.ticket_void_failed");
            ActivityLog.Write(s, now, user, ActivityActions.TicketVoided, t.TicketNr.ToString(System.Globalization.CultureInfo.InvariantCulture), why);
            return s.Tickets.GetById(t.Id)!;
        });
    }

    // ---- reads --------------------------------------------------------------
    public List<WeighingTicket> GetOpenTickets() => store.Read(s => s.Tickets.GetOpen());

    /// <summary>
    /// The open tickets, the drop-down lists and the fees of the weighing screen from ONE database read. The screen refreshes after
    /// every weighing; six separate reads meant six connections opened and closed each time.
    /// </summary>
    public WeighingScreenData GetScreenData()
    {
        return store.Read(s => new WeighingScreenData
        {
            OpenTickets = s.Tickets.GetOpen(),
            Customers = s.Customers.GetAll(false).Select(c => c.Name).ToList(),
            Materials = s.Materials.GetAll(false).Select(m => m.Name).ToList(),
            Locations = s.Locations.GetAll().Select(l => l.Name).ToList(),
            Plates = s.Vehicles.GetAll().Select(v => v.LicensePlate).ToList(),
            Fees = MasterDataService.LoadSchedule(s)
        });
    }
    public WeighingTicket? GetTicket(int id) => store.Read(s => s.Tickets.GetById(id));
    public List<WeighingTicket> Search(TicketFilter filter) => store.Read(s => s.Tickets.Search(filter));
    public TicketSummary Summarize(TicketFilter filter) => store.Read(s => s.Tickets.Summarize(filter));

    /// <summary>The list and the totals of one search, read together so they always agree.</summary>
    public (List<WeighingTicket> Rows, TicketSummary Summary) SearchWithSummary(TicketFilter filter, int displayLimit)
    {
        TicketFilter shown = filter.Clone();
        shown.Limit = displayLimit;
        return store.Read(s => (s.Tickets.Search(shown), s.Tickets.Summarize(filter)));
    }

    /// <summary>
    /// Hands every ticket of a search to <paramref name="consume"/> one at a time while the database is still reading them, so an
    /// export of years of tickets never holds the whole history in memory. The sequence is only valid inside the call.
    /// </summary>
    public T ReadTickets<T>(TicketFilter filter, Func<IEnumerable<WeighingTicket>, T> consume) => store.Read(s => consume(s.Tickets.Stream(filter)));

    /// <summary>Writes the tickets of a search to a CSV file without loading them all first. Returns how many were written.</summary>
    public int ExportCsv(string path, TicketFilter filter, ITranslator translator, bool detailed)
    {
        return ReadTickets(filter, rows =>
        {
            int count = 0;
            IEnumerable<WeighingTicket> counted = rows.Select(t => { count++; return t; });
            Reports.TicketCsvExporter.Write(path, counted, translator, detailed);
            return count;
        });
    }

    /// <summary>Everything the slip needs, built from the ticket's own snapshot columns. COMPLETED tickets only.</summary>
    public ReceiptModel GetReceipt(int ticketId, ITranslator translator)
    {
        return store.Read(s =>
        {
            WeighingTicket t = s.Tickets.GetById(ticketId) ?? throw new BusinessRuleException("err.ticket_not_found");
            if (t.Status != TicketStatus.Completed) throw new BusinessRuleException("err.receipt_needs_completed", t.Status);
            return ReceiptFormatter.Build(t, s.Company.Get(), translator);
        });
    }

    // ---- helpers ------------------------------------------------------------
    static void RequireActive(UserAccount? user)
    {
        if (user == null || !user.IsActive) throw new BusinessRuleException("err.sign_in_first");
    }

    static void RequireCustomerAndMaterial(string? customer, string? material)
    {
        if (customer == null) throw new BusinessRuleException("err.customer_required");
        if (material == null) throw new BusinessRuleException("err.material_required");
    }

    static bool SameWeight(double a, double b) => Math.Abs(a - b) < 0.0005;

    /// <summary>The upper-case code of a truck type; null for empty text (and always null while the feature is locked); an error for a name that is not a truck type.</summary>
    string? ReadTruckType(string? text)
    {
        if (!TruckFeesOn) return null;
        string? clean = TextUtil.Clean(text);
        if (clean == null) return null;
        return TruckTypes.Normalize(clean) ?? throw new BusinessRuleException("err.truck_type_invalid");
    }

    /// <summary>What a truck of this type pays: its own fee, or the company's standard fee for "other" (and for everybody while the feature is locked).</summary>
    decimal FeeFor(IStoreSession s, string? truckType)
    {
        if (!TruckFeesOn) return s.Company.Get().WeighingFeeEtb;
        if (truckType == null) return 0m;
        if (truckType == TruckTypes.Other) return s.Company.Get().WeighingFeeEtb;
        return s.Fees.GetAll().TryGetValue(truckType, out decimal fee) ? fee : 0m;
    }

    static string? RawFor(string pass, string? raw, bool manual, UserAccount user)
    {
        if (manual) return pass + ":MANUAL(" + user.Username + ")";
        string? r = TextUtil.Clean(raw);
        return r == null ? null : pass + ":" + r;
    }

    void ApplyDetails(IStoreSession s, WeighingTicket t, TicketDetails d, DateTime now, bool updateTrailer)
    {
        Customer? c = ResolveCustomer(s, TextUtil.Clean(d.Customer), now);
        Material? m = ResolveMaterial(s, TextUtil.Clean(d.Material), now);
        Location? from = ResolveLocation(s, d.ComeFrom);
        Location? to = ResolveLocation(s, d.GoFrom);

        if (updateTrailer) t.TrailerPlateSnapshot = TextUtil.Plate(d.TrailerPlate);
        t.CustomerId = c?.Id; t.CustomerNameSnapshot = c?.Name;
        t.MaterialId = m?.Id; t.MaterialNameSnapshot = m?.Name;
        t.ComeFromId = from?.Id; t.ComeFromText = from?.Name;
        t.GoFromId = to?.Id; t.GoFromText = to?.Name;
        t.Explanation = TextUtil.Clean(d.Explanation);
        // the truck type (and with it the fee) can be chosen or corrected only until the ticket is completed
        string? truck = ReadTruckType(d.TruckType);
        if (truck != null && t.Status == TicketStatus.Open) t.TruckType = truck;
    }

    static Customer? ResolveCustomer(IStoreSession s, string? name, DateTime now)
    {
        if (name == null) return null;
        Customer? c = s.Customers.FindByName(name);
        if (c == null)
        {
            c = new Customer { Name = name, IsActive = true };
            c.Id = s.Customers.Insert(c, now);
        }
        else if (!c.IsActive) throw new BusinessRuleException("err.customer_inactive", c.Name);
        return c;
    }

    static Material? ResolveMaterial(IStoreSession s, string? name, DateTime now)
    {
        if (name == null) return null;
        Material? m = s.Materials.FindByName(name);
        if (m == null)
        {
            m = new Material { Name = name, Unit = "kg", IsActive = true };   // code stays NULL until an ADMIN sets one
            m.Id = s.Materials.Insert(m, now);
        }
        else if (!m.IsActive) throw new BusinessRuleException("err.material_inactive", m.Name);
        return m;
    }

    static Location? ResolveLocation(IStoreSession s, string? text)
    {
        string? name = TextUtil.Clean(text);
        if (name == null) return null;
        Location? l = s.Locations.FindByName(name);
        if (l == null)
        {
            l = new Location { Name = name };
            l.Id = s.Locations.Insert(name);
        }
        return l;
    }
}

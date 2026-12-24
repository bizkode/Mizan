using System.Text;
using Mizan.Core.Abstractions;
using Mizan.Core.Domain;
using Microsoft.Data.Sqlite;

namespace Mizan.Data.Repositories;

/// <summary>
/// SQL for weighing_tickets. There is intentionally NO delete method: tickets are voided, never removed
/// (a database trigger refuses DELETE as a second line of defence).
/// </summary>
internal sealed class TicketRepository : ITicketRepository
{
    readonly Db db;
    public TicketRepository(Db db) { this.db = db; }

    const string Select =
        "SELECT t.id, t.ticket_nr, t.vehicle_id, t.customer_id, t.material_id, t.operator_id, t.second_operator_id, t.come_from_id, t.go_from_id, " +
        "t.license_plate_snapshot, t.trailer_plate_snapshot, t.customer_name_snapshot, t.material_name_snapshot, t.come_from_text, t.go_from_text, t.explanation, t.truck_type, " +
        "t.first_weight_kg, t.first_alibi_nr, t.first_is_manual, t.enter_datetime, " +
        "t.second_weight_kg, t.second_alibi_nr, t.second_is_manual, t.exit_datetime, " +
        "t.net_weight_kg, t.weighing_fee_cents, t.transaction_type, t.status, t.raw_serial_payload, t.created_at, t.updated_at, " +
        "u.full_name AS first_operator_name, u2.full_name AS second_operator_name " +
        "FROM weighing_tickets t JOIN users u ON u.id = t.operator_id LEFT JOIN users u2 ON u2.id = t.second_operator_id";

    /// <summary>
    /// ticket_nr is allocated INSIDE the INSERT statement (highest + 1, or the configured first number for an empty table),
    /// so numbering is sequential and gap-free for the lifetime of the database, voided tickets included.
    /// </summary>
    public void Insert(WeighingTicket t, DateTime now)
    {
        db.Execute(
            "INSERT INTO weighing_tickets (ticket_nr, vehicle_id, customer_id, material_id, operator_id, come_from_id, go_from_id, " +
            "license_plate_snapshot, trailer_plate_snapshot, customer_name_snapshot, material_name_snapshot, come_from_text, go_from_text, explanation, truck_type, " +
            "first_weight_kg, first_alibi_nr, first_is_manual, enter_datetime, status, raw_serial_payload, created_at, updated_at) " +
            "VALUES ((SELECT COALESCE(MAX(ticket_nr) + 1, (SELECT first_ticket_nr FROM company_settings WHERE id = 1)) FROM weighing_tickets), " +
            "@VehicleId, @CustomerId, @MaterialId, @OperatorId, @ComeFromId, @GoFromId, " +
            "@LicensePlateSnapshot, @TrailerPlateSnapshot, @CustomerNameSnapshot, @MaterialNameSnapshot, @ComeFromText, @GoFromText, @Explanation, @TruckType, " +
            "@FirstWeightKg, @FirstAlibiNr, @FirstIsManual, @EnterDateTime, 'OPEN', @RawSerialPayload, @Now, @Now)",
            new
            {
                t.VehicleId, t.CustomerId, t.MaterialId, t.OperatorId, t.ComeFromId, t.GoFromId,
                t.LicensePlateSnapshot, t.TrailerPlateSnapshot, t.CustomerNameSnapshot, t.MaterialNameSnapshot, t.ComeFromText, t.GoFromText, t.Explanation, t.TruckType,
                t.FirstWeightKg, t.FirstAlibiNr, t.FirstIsManual, t.EnterDateTime, t.RawSerialPayload, Now = now
            });
        t.Id = (int)db.LastInsertRowId();
        t.TicketNr = (int)db.ScalarLong("SELECT ticket_nr FROM weighing_tickets WHERE id = @Id", new { t.Id });
    }

    public WeighingTicket? GetById(int id) => db.QueryOne(Select + " WHERE t.id = @id", new { id }, Map);

    public WeighingTicket? GetByTicketNr(int ticketNr) => db.QueryOne(Select + " WHERE t.ticket_nr = @ticketNr", new { ticketNr }, Map);

    public WeighingTicket? GetOpenByVehicle(int vehicleId) =>
        db.QueryOne(Select + " WHERE t.vehicle_id = @vehicleId AND t.status = 'OPEN'", new { vehicleId }, Map);

    /// <summary>Trucks currently inside the yard, oldest first.</summary>
    public List<WeighingTicket> GetOpen() =>
        db.Query(Select + " WHERE t.status = 'OPEN' ORDER BY t.enter_datetime, t.ticket_nr", null, Map);

    public int CountAll() => (int)db.ScalarLong("SELECT COUNT(*) FROM weighing_tickets");

    public int CountWeighed() => (int)db.ScalarLong("SELECT COUNT(*) FROM weighing_tickets WHERE second_weight_kg IS NOT NULL");

    public List<WeighingTicket> Search(TicketFilter filter)
    {
        string sql = SearchSql(filter, out Dictionary<string, object> p);
        return db.Query(sql, p, Map);
    }

    /// <summary>The same rows as <see cref="Search"/>, one at a time (for exports of a very long history).</summary>
    public IEnumerable<WeighingTicket> Stream(TicketFilter filter)
    {
        string sql = SearchSql(filter, out Dictionary<string, object> p);
        return db.QueryStream(sql, p, Map);
    }

    static string SearchSql(TicketFilter? filter, out Dictionary<string, object> p)
    {
        p = new Dictionary<string, object>();
        string sql = Select + BuildWhere(filter, p) + " ORDER BY t.ticket_nr DESC";
        if (filter != null && filter.Limit > 0)
        {
            sql += " LIMIT @Limit";
            p["Limit"] = filter.Limit;
        }
        return sql;
    }

    public TicketSummary Summarize(TicketFilter filter)
    {
        var p = new Dictionary<string, object>();
        string sql =
            "SELECT COUNT(*) AS cnt, " +
            "COALESCE(SUM(CASE WHEN t.status = 'COMPLETED' THEN 1 ELSE 0 END), 0) AS completed_cnt, " +
            "COALESCE(SUM(CASE WHEN t.status = 'VOIDED' THEN 1 ELSE 0 END), 0) AS voided_cnt, " +
            "COALESCE(SUM(CASE WHEN t.status = 'COMPLETED' THEN t.net_weight_kg END), 0) AS total_net, " +
            "COALESCE(SUM(CASE WHEN t.status = 'COMPLETED' AND t.transaction_type = 'INBOUND'  THEN t.net_weight_kg END), 0) AS inbound_net, " +
            "COALESCE(SUM(CASE WHEN t.status = 'COMPLETED' AND t.transaction_type = 'OUTBOUND' THEN t.net_weight_kg END), 0) AS outbound_net, " +
            "COALESCE(SUM(CASE WHEN t.status = 'COMPLETED' THEN t.weighing_fee_cents ELSE 0 END), 0) AS total_fee_cents " +
            "FROM weighing_tickets t" + BuildWhere(filter, p);
        return db.QueryOne(sql, p, r => new TicketSummary
        {
            TicketCount = Rd.Int(r, "cnt"),
            CompletedCount = Rd.Int(r, "completed_cnt"),
            VoidedCount = Rd.Int(r, "voided_cnt"),
            TotalNetKg = Rd.Dbl(r, "total_net"),
            InboundNetKg = Rd.Dbl(r, "inbound_net"),
            OutboundNetKg = Rd.Dbl(r, "outbound_net"),
            TotalFeeEtb = Rd.Long(r, "total_fee_cents") / 100m
        }) ?? new TicketSummary();
    }

    /// <summary>2nd weighing. Only succeeds on a ticket that is still OPEN; returns false otherwise.</summary>
    public bool Complete(int id, TicketCompletion c)
    {
        long feeCents = (long)Math.Round(c.WeighingFeeEtb * 100m);
        return db.Execute(
            "UPDATE weighing_tickets SET second_weight_kg = @SecondWeightKg, second_alibi_nr = @SecondAlibiNr, second_is_manual = @SecondIsManual, " +
            "exit_datetime = @ExitDateTime, net_weight_kg = @NetWeightKg, weighing_fee_cents = @feeCents, transaction_type = @TransactionType, status = 'COMPLETED', " +
            "second_operator_id = @SecondOperatorId, raw_serial_payload = @RawPayload, updated_at = @Now WHERE id = @id AND status = 'OPEN'",
            new { c.SecondWeightKg, c.SecondAlibiNr, c.SecondIsManual, c.ExitDateTime, c.NetWeightKg, feeCents, c.TransactionType, c.SecondOperatorId, c.RawPayload, c.Now, id }) == 1;
    }

    /// <summary>Non-weight edits. Ids and snapshot text are written together so they can never drift apart.</summary>
    public bool UpdateMetadata(WeighingTicket t, DateTime now) => db.Execute(
        "UPDATE weighing_tickets SET customer_id = @CustomerId, material_id = @MaterialId, come_from_id = @ComeFromId, go_from_id = @GoFromId, " +
        "trailer_plate_snapshot = @TrailerPlateSnapshot, customer_name_snapshot = @CustomerNameSnapshot, material_name_snapshot = @MaterialNameSnapshot, " +
        "come_from_text = @ComeFromText, go_from_text = @GoFromText, explanation = @Explanation, truck_type = @TruckType, updated_at = @Now " +
        "WHERE id = @Id AND status <> 'VOIDED'",
        new
        {
            t.CustomerId, t.MaterialId, t.ComeFromId, t.GoFromId, t.TrailerPlateSnapshot, t.CustomerNameSnapshot, t.MaterialNameSnapshot,
            t.ComeFromText, t.GoFromText, t.Explanation, t.TruckType, Now = now, t.Id
        }) == 1;

    public bool Void(int id, string explanation, DateTime now) => db.Execute(
        "UPDATE weighing_tickets SET status = 'VOIDED', explanation = @explanation, updated_at = @now WHERE id = @id AND status <> 'VOIDED'",
        new { explanation, now, id }) == 1;

    // ---- filter -> WHERE ------------------------------------------------------
    static string BuildWhere(TicketFilter? f, Dictionary<string, object> p)
    {
        if (f == null) return "";
        var w = new List<string>();

        if (!string.IsNullOrEmpty(f.TicketNrText))
        {
            w.Add("CAST(t.ticket_nr AS TEXT) LIKE @nr ESCAPE '\\'");
            p["nr"] = "%" + EscapeLike(f.TicketNrText.Trim()) + "%";
        }
        if (!string.IsNullOrEmpty(f.LicensePlate))
        {
            w.Add("(t.license_plate_snapshot LIKE @plate ESCAPE '\\' OR COALESCE(t.trailer_plate_snapshot, '') LIKE @plate ESCAPE '\\')");
            p["plate"] = "%" + EscapeLike(f.LicensePlate.Trim()) + "%";
        }
        if (!string.IsNullOrEmpty(f.Customer))
        {
            w.Add("t.customer_name_snapshot LIKE @customer ESCAPE '\\'");
            p["customer"] = "%" + EscapeLike(f.Customer.Trim()) + "%";
        }
        if (!string.IsNullOrEmpty(f.Material))
        {
            w.Add("t.material_name_snapshot LIKE @material ESCAPE '\\'");
            p["material"] = "%" + EscapeLike(f.Material.Trim()) + "%";
        }
        AddRange(w, p, "t.enter_datetime", "enterFrom", "enterTo", f.EnterFrom, f.EnterTo);
        AddRange(w, p, "t.exit_datetime", "exitFrom", "exitTo", f.ExitFrom, f.ExitTo);
        AddRange(w, p, "t.created_at", "createdFrom", "createdTo", f.CreatedFrom, f.CreatedTo);
        AddRange(w, p, "t.updated_at", "updatedFrom", "updatedTo", f.UpdatedFrom, f.UpdatedTo);

        if (f.AnyDateFrom.HasValue || f.AnyDateTo.HasValue)
        {
            // Matches when ANY ticket date (enter, exit, created or updated) falls inside the requested range.
            string[] dateCols = { "t.enter_datetime", "t.exit_datetime", "t.created_at", "t.updated_at" };
            var branches = new List<string>();
            if (f.AnyDateFrom.HasValue) p["anyFrom"] = f.AnyDateFrom.Value.Date;
            if (f.AnyDateTo.HasValue) p["anyTo"] = f.AnyDateTo.Value.Date.AddDays(1);
            foreach (string col in dateCols)
            {
                if (f.AnyDateFrom.HasValue && f.AnyDateTo.HasValue) branches.Add("(" + col + " >= @anyFrom AND " + col + " < @anyTo)");
                else if (f.AnyDateFrom.HasValue) branches.Add("(" + col + " >= @anyFrom)");
                else branches.Add("(" + col + " < @anyTo)");
            }
            w.Add("(" + string.Join(" OR ", branches) + ")");
        }

        if (f.Statuses != null && f.Statuses.Count > 0) AddStatus(w, p, f.Statuses);

        if (w.Count == 0) return "";
        return new StringBuilder(" WHERE ").Append(string.Join(" AND ", w)).ToString();
    }

    static readonly string[] AllStatuses = { TicketStatus.Open, TicketStatus.Completed, TicketStatus.Voided };

    /// <summary>
    /// One status is an equality and "two of the three" is "not the third": both let SQLite walk the ticket-number index (newest first)
    /// and stop after the LIMIT, instead of collecting and sorting every completed ticket of the history.
    /// </summary>
    static void AddStatus(List<string> w, Dictionary<string, object> p, List<string> statuses)
    {
        List<string> distinct = statuses.Distinct().ToList();
        if (distinct.Count == 1)
        {
            w.Add("t.status = @st0");
            p["st0"] = distinct[0];
        }
        else if (distinct.Count == AllStatuses.Length - 1 && distinct.All(s => AllStatuses.Contains(s)))
        {
            w.Add("t.status <> @stNot");
            p["stNot"] = AllStatuses.Single(s => !distinct.Contains(s));
        }
        else
        {
            var names = new List<string>();
            for (int i = 0; i < distinct.Count; i++)
            {
                string n = "st" + i;
                names.Add("@" + n);
                p[n] = distinct[i];
            }
            w.Add("t.status IN (" + string.Join(", ", names) + ")");
        }
    }

    // whole-day, inclusive range on an ISO text column: >= from 00:00:00 and < (to + 1 day) 00:00:00
    static void AddRange(List<string> w, Dictionary<string, object> p, string column, string fromName, string toName, DateTime? from, DateTime? to)
    {
        if (from.HasValue) { w.Add(column + " >= @" + fromName); p[fromName] = from.Value.Date; }
        if (to.HasValue) { w.Add(column + " < @" + toName); p[toName] = to.Value.Date.AddDays(1); }
    }

    static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    static WeighingTicket Map(SqliteDataReader r) => new()
    {
        Id = Rd.Int(r, "id"),
        TicketNr = Rd.Int(r, "ticket_nr"),
        VehicleId = Rd.Int(r, "vehicle_id"),
        CustomerId = Rd.IntN(r, "customer_id"),
        MaterialId = Rd.IntN(r, "material_id"),
        OperatorId = Rd.Int(r, "operator_id"),
        SecondOperatorId = Rd.IntN(r, "second_operator_id"),
        ComeFromId = Rd.IntN(r, "come_from_id"),
        GoFromId = Rd.IntN(r, "go_from_id"),
        LicensePlateSnapshot = Rd.Text(r, "license_plate_snapshot"),
        TrailerPlateSnapshot = Rd.Str(r, "trailer_plate_snapshot"),
        CustomerNameSnapshot = Rd.Str(r, "customer_name_snapshot"),
        MaterialNameSnapshot = Rd.Str(r, "material_name_snapshot"),
        ComeFromText = Rd.Str(r, "come_from_text"),
        GoFromText = Rd.Str(r, "go_from_text"),
        Explanation = Rd.Str(r, "explanation"),
        TruckType = Rd.Str(r, "truck_type"),
        FirstWeightKg = Rd.Dbl(r, "first_weight_kg"),
        FirstAlibiNr = Rd.LongN(r, "first_alibi_nr"),
        FirstIsManual = Rd.Bool(r, "first_is_manual"),
        EnterDateTime = Rd.DateN(r, "enter_datetime") ?? DateTime.MinValue,
        SecondWeightKg = Rd.DblN(r, "second_weight_kg"),
        SecondAlibiNr = Rd.LongN(r, "second_alibi_nr"),
        SecondIsManual = Rd.Bool(r, "second_is_manual"),
        ExitDateTime = Rd.DateN(r, "exit_datetime"),
        NetWeightKg = Rd.DblN(r, "net_weight_kg"),
        WeighingFeeEtb = Rd.Long(r, "weighing_fee_cents") / 100m,
        TransactionType = Rd.Str(r, "transaction_type"),
        Status = Rd.Text(r, "status"),
        RawSerialPayload = Rd.Str(r, "raw_serial_payload"),
        CreatedAt = Rd.Str(r, "created_at"),
        UpdatedAt = Rd.Str(r, "updated_at"),
        FirstOperatorName = Rd.Str(r, "first_operator_name"),
        SecondOperatorName = Rd.Str(r, "second_operator_name"),
        OperatorName = Rd.Str(r, "second_operator_name") ?? Rd.Str(r, "first_operator_name")
    };
}

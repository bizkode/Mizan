using Mizan.Core.Abstractions;
using Mizan.Core.Domain;
using Mizan.Core.Services;
using Microsoft.Data.Sqlite;

namespace Mizan.Data.Repositories;

/// <summary>The weighing fee of each truck type that has an icon.</summary>
internal sealed class TruckFeeRepository : ITruckFeeRepository
{
    readonly Db db;
    public TruckFeeRepository(Db db) { this.db = db; }

    public Dictionary<string, decimal> GetAll()
    {
        var fees = new Dictionary<string, decimal>();
        foreach (var (type, cents) in db.Query("SELECT truck_type, fee_cents FROM truck_fees", null, r => (Rd.Text(r, "truck_type"), Rd.Long(r, "fee_cents"))))
            fees[type] = cents / 100m;
        return fees;
    }

    public void Set(string truckType, decimal fee, DateTime now) => db.Execute(
        "INSERT INTO truck_fees (truck_type, fee_cents, updated_at) VALUES (@truckType, @cents, @now) " +
        "ON CONFLICT(truck_type) DO UPDATE SET fee_cents = excluded.fee_cents, updated_at = excluded.updated_at",
        new { truckType, cents = (long)Math.Round(fee * 100m), now });
}

/// <summary>
/// SQL for activity_log. There is no update and no delete method on purpose: the database refuses both as well
/// (triggers), so the log cannot be rewritten by the program or by anybody editing the file.
/// </summary>
internal sealed class ActivityRepository : IActivityRepository
{
    readonly Db db;
    public ActivityRepository(Db db) { this.db = db; }

    public void Insert(ActivityEntry e) => db.Execute(
        "INSERT INTO activity_log (at, user_id, username, full_name, role, action, subject, args) " +
        "VALUES (@At, @UserId, @Username, @FullName, @Role, @Action, @Subject, @args)",
        new { e.At, e.UserId, e.Username, e.FullName, e.Role, e.Action, e.Subject, args = ActivityLog.EncodeArgs(e.Args) });

    public List<ActivityEntry> Search(ActivityFilter filter)
    {
        var p = new Dictionary<string, object>();
        string where = BuildWhere(filter, p, withCursor: true);
        p["limit"] = Math.Clamp(filter.Limit, 1, 1000);
        return db.Query(
            "SELECT id, at, user_id, username, full_name, role, action, subject, args FROM activity_log" + where + " ORDER BY id DESC LIMIT @limit",
            p, Map);
    }

    public int Count(ActivityFilter filter)
    {
        var p = new Dictionary<string, object>();
        return (int)db.ScalarLong("SELECT COUNT(*) FROM activity_log" + BuildWhere(filter, p, withCursor: false), p);
    }

    static string BuildWhere(ActivityFilter f, Dictionary<string, object> p, bool withCursor)
    {
        var w = new List<string>();
        if (f.From.HasValue) { w.Add("at >= @from"); p["from"] = f.From.Value.Date; }
        if (f.To.HasValue) { w.Add("at < @to"); p["to"] = f.To.Value.Date.AddDays(1); }
        if (withCursor && f.BeforeId.HasValue) { w.Add("id < @before"); p["before"] = f.BeforeId.Value; }
        string? text = Core.Common.TextUtil.Clean(f.Text);
        if (text != null)
        {
            w.Add("(username LIKE @text ESCAPE '\\' OR full_name LIKE @text ESCAPE '\\' OR action LIKE @text ESCAPE '\\' " +
                  "OR COALESCE(subject, '') LIKE @text ESCAPE '\\' OR COALESCE(args, '') LIKE @text ESCAPE '\\')");
            p["text"] = "%" + text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
        }
        return w.Count == 0 ? "" : " WHERE " + string.Join(" AND ", w);
    }

    static ActivityEntry Map(SqliteDataReader r) => new()
    {
        Id = Rd.Long(r, "id"),
        At = Rd.DateN(r, "at") ?? DateTime.MinValue,
        UserId = Rd.IntN(r, "user_id"),
        Username = Rd.Text(r, "username"),
        FullName = Rd.Text(r, "full_name"),
        Role = Rd.Text(r, "role"),
        Action = Rd.Text(r, "action"),
        Subject = Rd.Str(r, "subject"),
        Args = ActivityLog.DecodeArgs(Rd.Str(r, "args"))
    };
}

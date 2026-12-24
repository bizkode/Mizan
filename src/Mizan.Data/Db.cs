using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using Microsoft.Data.Sqlite;

namespace Mizan.Data;

/// <summary>Date/time text helpers. All date-times are stored as "yyyy-MM-ddTHH:mm:ss" TEXT in company time (GMT+3); it sorts correctly as text.</summary>
public static class DbFormat
{
    public const string IsoPattern = "yyyy-MM-dd'T'HH:mm:ss";

    public static string ToIso(DateTime value) => value.ToString(IsoPattern, CultureInfo.InvariantCulture);

    public static DateTime? ParseIso(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        if (DateTime.TryParseExact(text, IsoPattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
        return null;
    }
}

/// <summary>Null-safe column readers (by column name).</summary>
public static class Rd
{
    // The typed getters read straight from the database row. The old GetValue + Convert pair boxed every cell into an object first,
    // which on a page of tickets (about thirty columns each) meant thousands of short-lived allocations per search.
    public static string? Str(SqliteDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? null : r.GetString(i);
    }
    public static string Text(SqliteDataReader r, string col) => Str(r, col) ?? "";
    public static int Int(SqliteDataReader r, string col) => r.GetInt32(r.GetOrdinal(col));
    public static int? IntN(SqliteDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? null : r.GetInt32(i);
    }
    public static long Long(SqliteDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? 0L : r.GetInt64(i);
    }
    public static long? LongN(SqliteDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? null : r.GetInt64(i);
    }
    public static double Dbl(SqliteDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? 0.0 : r.GetDouble(i);
    }
    public static double? DblN(SqliteDataReader r, string col)
    {
        int i = r.GetOrdinal(col);
        return r.IsDBNull(i) ? null : r.GetDouble(i);
    }
    public static bool Bool(SqliteDataReader r, string col) => Long(r, col) != 0;
    public static DateTime? DateN(SqliteDataReader r, string col) => DbFormat.ParseIso(Str(r, col));
}

/// <summary>
/// One open connection inside one transaction. Repositories receive a Db, so several repository calls share a single atomic
/// transaction. Every value travels as a bound parameter - the SQL text never contains user input.
/// </summary>
public sealed class Db
{
    readonly SqliteConnection connection;

    internal Db(SqliteConnection connection) { this.connection = connection; }

    /// <param name="args">An anonymous object (property names become @names) or an IDictionary of name to value.</param>
    public int Execute(string sql, object? args = null)
    {
        using SqliteCommand cmd = Prepare(sql, args);
        return cmd.ExecuteNonQuery();
    }

    public object? Scalar(string sql, object? args = null)
    {
        using SqliteCommand cmd = Prepare(sql, args);
        object? v = cmd.ExecuteScalar();
        return v == DBNull.Value ? null : v;
    }

    public long ScalarLong(string sql, object? args = null)
    {
        object? v = Scalar(sql, args);
        return v == null ? 0L : Convert.ToInt64(v, CultureInfo.InvariantCulture);
    }

    public long LastInsertRowId() => ScalarLong("SELECT last_insert_rowid()");

    public List<T> Query<T>(string sql, object? args, Func<SqliteDataReader, T> map)
    {
        var list = new List<T>();
        using SqliteCommand cmd = Prepare(sql, args);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) list.Add(map(r));
        return list;
    }

    /// <summary>
    /// Like <see cref="Query{T}"/> but hands the rows over one at a time while the reader is still open, so a huge result (an export
    /// of every ticket) never has to sit in memory at once. Consume it completely before the transaction ends.
    /// </summary>
    public IEnumerable<T> QueryStream<T>(string sql, object? args, Func<SqliteDataReader, T> map)
    {
        using SqliteCommand cmd = Prepare(sql, args);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) yield return map(r);
    }

    public T? QueryOne<T>(string sql, object? args, Func<SqliteDataReader, T> map) where T : class
    {
        List<T> rows = Query(sql, args, map);
        return rows.Count > 0 ? rows[0] : null;
    }

    SqliteCommand Prepare(string sql, object? args)
    {
        SqliteCommand cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        Bind(cmd, args);
        return cmd;
    }

    // reflection is slow, so the property list of each argument type (an anonymous type per call site) is looked up once
    static readonly ConcurrentDictionary<Type, PropertyInfo[]> ArgProperties = new();

    static void Bind(SqliteCommand cmd, object? args)
    {
        if (args == null) return;
        if (args is IDictionary<string, object> dict)
        {
            foreach (KeyValuePair<string, object> kv in dict) AddParameter(cmd, kv.Key, kv.Value);
            return;
        }
        foreach (PropertyInfo p in ArgProperties.GetOrAdd(args.GetType(), static t => t.GetProperties()))
            AddParameter(cmd, p.Name, p.GetValue(args, null));
    }

    static void AddParameter(SqliteCommand cmd, string name, object? value)
    {
        if (value is DateTime dt) value = DbFormat.ToIso(dt);
        else if (value is bool b) value = b ? 1 : 0;
        cmd.Parameters.AddWithValue(name.StartsWith('@') ? name : "@" + name, value ?? DBNull.Value);
    }
}

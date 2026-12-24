using Mizan.Core.Abstractions;
using Microsoft.Data.Sqlite;

namespace Mizan.Data;

/// <summary>
/// The SQLite implementation of <see cref="IStore"/>. Every Run() opens its own short-lived connection, starts a write
/// transaction, hands the repositories to the work, then commits (or rolls back when the work throws).
/// WAL journal + synchronous=FULL: a power cut at the weighbridge can never corrupt a committed ticket.
/// </summary>
public sealed class SqliteStore : IStore
{
    readonly string connectionString;
    public string Location { get; }

    SqliteStore(string path)
    {
        Location = path;
        var b = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false          // the file is released the moment a connection closes (backups, "clean data" in the installer)
        };
        connectionString = b.ToString();
    }

    /// <summary>Creates the database file when missing and brings the schema up to date.</summary>
    public static SqliteStore Open(string path)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var store = new SqliteStore(path);
        store.Migrate();
        return store;
    }

    public T Run<T>(Func<IStoreSession, T> work)
    {
        using SqliteConnection cn = OpenConnection();
        Exec(cn, "BEGIN IMMEDIATE");
        try
        {
            T result = work(new SqliteSession(new Db(cn)));
            Exec(cn, "COMMIT");
            return result;
        }
        catch
        {
            try { Exec(cn, "ROLLBACK"); } catch { /* the original error is the one that matters */ }
            throw;
        }
    }

    public void Run(Action<IStoreSession> work) => Run<object?>(s => { work(s); return null; });

    /// <summary>
    /// Read-only work. No write lock is taken (in WAL mode a reader never blocks the writer, nor the other way round), the whole
    /// read sees one consistent snapshot, and the database itself refuses any write made from inside it.
    /// </summary>
    public T Read<T>(Func<IStoreSession, T> work)
    {
        using SqliteConnection cn = OpenConnection(readOnly: true);
        Exec(cn, "BEGIN");
        try { return work(new SqliteSession(new Db(cn))); }
        finally { try { Exec(cn, "ROLLBACK"); } catch { /* a read has nothing to lose */ } }
    }

    SqliteConnection OpenConnection(bool readOnly = false, bool setJournalMode = false)
    {
        var cn = new SqliteConnection(connectionString);
        cn.Open();
        Exec(cn, "PRAGMA busy_timeout = 5000");
        if (setJournalMode) Exec(cn, "PRAGMA journal_mode = WAL");   // stored in the file: needed once, not on every connection
        if (readOnly)
        {
            // pages come straight from the operating system's cache (memory-mapped) instead of being copied through read calls
            Exec(cn, "PRAGMA query_only = ON");
            Exec(cn, "PRAGMA mmap_size = 268435456");
            Exec(cn, "PRAGMA temp_store = MEMORY");
        }
        else
        {
            Exec(cn, "PRAGMA foreign_keys = ON");
            Exec(cn, "PRAGMA synchronous = FULL");
        }
        return cn;
    }

    void Migrate()
    {
        using SqliteConnection cn = OpenConnection(setJournalMode: true);
        long current = ScalarLong(cn, "PRAGMA user_version");
        // A migration may rebuild a table (SQLite cannot alter a CHECK). That needs foreign keys off - the setting cannot be changed
        // inside a transaction - so they are off for the migrations and checked explicitly after each one.
        Exec(cn, "PRAGMA foreign_keys = OFF");
        try
        {
            foreach (Migration m in Schema.Migrations)
            {
                if (m.Version <= current) continue;
                Exec(cn, "BEGIN IMMEDIATE");
                try
                {
                    foreach (string statement in m.Statements) Exec(cn, statement);
                    if (HasForeignKeyProblems(cn)) throw new InvalidOperationException("Database upgrade " + m.Version + " would break references between tables.");
                    Exec(cn, "PRAGMA user_version = " + m.Version);   // PRAGMA cannot take a bound parameter; Version is our own int
                    Exec(cn, "COMMIT");
                }
                catch
                {
                    try { Exec(cn, "ROLLBACK"); } catch { }
                    throw;
                }
            }
        }
        finally { Exec(cn, "PRAGMA foreign_keys = ON"); }
    }

    static bool HasForeignKeyProblems(SqliteConnection cn)
    {
        using SqliteCommand cmd = cn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_key_check";
        using SqliteDataReader r = cmd.ExecuteReader();
        return r.Read();
    }

    /// <summary>Schema version of the opened database (for the About / diagnostics screen and the tests).</summary>
    public int SchemaVersion
    {
        get
        {
            using SqliteConnection cn = OpenConnection();
            return (int)ScalarLong(cn, "PRAGMA user_version");
        }
    }

    /// <summary>A consistent copy of the live database in one file (safe while the program is running).</summary>
    public void BackupTo(string destinationFile)
    {
        string full = Path.GetFullPath(destinationFile);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        if (File.Exists(full)) File.Delete(full);
        using SqliteConnection cn = OpenConnection();
        using SqliteCommand cmd = cn.CreateCommand();
        cmd.CommandText = "VACUUM INTO @file";
        cmd.Parameters.AddWithValue("@file", full);
        cmd.ExecuteNonQuery();
    }

    static void Exec(SqliteConnection cn, string sql)
    {
        using SqliteCommand cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    static long ScalarLong(SqliteConnection cn, string sql)
    {
        using SqliteCommand cmd = cn.CreateCommand();
        cmd.CommandText = sql;
        object? v = cmd.ExecuteScalar();
        return v == null || v == DBNull.Value ? 0L : Convert.ToInt64(v, System.Globalization.CultureInfo.InvariantCulture);
    }
}

/// <summary>The repositories for one transaction.</summary>
internal sealed class SqliteSession : IStoreSession
{
    public SqliteSession(Db db)
    {
        Tickets = new Repositories.TicketRepository(db);
        Vehicles = new Repositories.VehicleRepository(db);
        Customers = new Repositories.CustomerRepository(db);
        Materials = new Repositories.MaterialRepository(db);
        Locations = new Repositories.LocationRepository(db);
        Users = new Repositories.UserRepository(db);
        Company = new Repositories.CompanySettingsRepository(db);
        Fees = new Repositories.TruckFeeRepository(db);
        Activity = new Repositories.ActivityRepository(db);
    }

    public ITicketRepository Tickets { get; }
    public IVehicleRepository Vehicles { get; }
    public ICustomerRepository Customers { get; }
    public IMaterialRepository Materials { get; }
    public ILocationRepository Locations { get; }
    public IUserRepository Users { get; }
    public ICompanySettingsRepository Company { get; }
    public ITruckFeeRepository Fees { get; }
    public IActivityRepository Activity { get; }
}

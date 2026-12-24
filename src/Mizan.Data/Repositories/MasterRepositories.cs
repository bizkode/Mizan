using Mizan.Core.Abstractions;
using Mizan.Core.Domain;
using Microsoft.Data.Sqlite;

namespace Mizan.Data.Repositories;

internal sealed class CustomerRepository : ICustomerRepository
{
    readonly Db db;
    public CustomerRepository(Db db) { this.db = db; }

    const string Select = "SELECT id, name, phone, tin_number, address, is_active, created_at FROM customers";

    public List<Customer> GetAll(bool includeInactive) =>
        db.Query(Select + (includeInactive ? "" : " WHERE is_active = 1") + " ORDER BY name COLLATE NOCASE", null, Map);

    public Customer? GetById(int id) => db.QueryOne(Select + " WHERE id = @id", new { id }, Map);
    public Customer? FindByName(string name) => db.QueryOne(Select + " WHERE name = @name", new { name }, Map);

    public int Insert(Customer c, DateTime now)
    {
        db.Execute("INSERT INTO customers (name, phone, tin_number, address, is_active, created_at) VALUES (@Name, @Phone, @TinNumber, @Address, @IsActive, @now)",
            new { c.Name, c.Phone, c.TinNumber, c.Address, c.IsActive, now });
        return (int)db.LastInsertRowId();
    }

    public void Update(Customer c) => db.Execute(
        "UPDATE customers SET name = @Name, phone = @Phone, tin_number = @TinNumber, address = @Address, is_active = @IsActive WHERE id = @Id",
        new { c.Name, c.Phone, c.TinNumber, c.Address, c.IsActive, c.Id });

    public void SetActive(int id, bool active) => db.Execute("UPDATE customers SET is_active = @active WHERE id = @id", new { active, id });

    static Customer Map(SqliteDataReader r) => new()
    {
        Id = Rd.Int(r, "id"), Name = Rd.Text(r, "name"), Phone = Rd.Str(r, "phone"), TinNumber = Rd.Str(r, "tin_number"),
        Address = Rd.Str(r, "address"), IsActive = Rd.Bool(r, "is_active"), CreatedAt = Rd.Str(r, "created_at")
    };
}

internal sealed class MaterialRepository : IMaterialRepository
{
    readonly Db db;
    public MaterialRepository(Db db) { this.db = db; }

    const string Select = "SELECT id, code, name, unit, is_active, created_at FROM materials";

    public List<Material> GetAll(bool includeInactive) =>
        db.Query(Select + (includeInactive ? "" : " WHERE is_active = 1") + " ORDER BY name COLLATE NOCASE", null, Map);

    public Material? GetById(int id) => db.QueryOne(Select + " WHERE id = @id", new { id }, Map);
    public Material? FindByName(string name) => db.QueryOne(Select + " WHERE name = @name", new { name }, Map);

    public int Insert(Material m, DateTime now)
    {
        db.Execute("INSERT INTO materials (code, name, unit, is_active, created_at) VALUES (@Code, @Name, @Unit, @IsActive, @now)",
            new { m.Code, m.Name, m.Unit, m.IsActive, now });
        return (int)db.LastInsertRowId();
    }

    public void Update(Material m) => db.Execute(
        "UPDATE materials SET code = @Code, name = @Name, unit = @Unit, is_active = @IsActive WHERE id = @Id",
        new { m.Code, m.Name, m.Unit, m.IsActive, m.Id });

    public void SetActive(int id, bool active) => db.Execute("UPDATE materials SET is_active = @active WHERE id = @id", new { active, id });

    static Material Map(SqliteDataReader r) => new()
    {
        Id = Rd.Int(r, "id"), Code = Rd.Str(r, "code"), Name = Rd.Text(r, "name"), Unit = Rd.Text(r, "unit"),
        IsActive = Rd.Bool(r, "is_active"), CreatedAt = Rd.Str(r, "created_at")
    };
}

internal sealed class VehicleRepository : IVehicleRepository
{
    readonly Db db;
    public VehicleRepository(Db db) { this.db = db; }

    const string Select =
        "SELECT v.id, v.license_plate, v.default_customer_id, c.name AS default_customer_name, v.last_known_tare_kg, v.notes, v.created_at " +
        "FROM vehicles v LEFT JOIN customers c ON c.id = v.default_customer_id";

    public List<Vehicle> GetAll() => db.Query(Select + " ORDER BY v.license_plate COLLATE NOCASE", null, Map);
    public Vehicle? GetById(int id) => db.QueryOne(Select + " WHERE v.id = @id", new { id }, Map);
    public Vehicle? FindByPlate(string plate) => db.QueryOne(Select + " WHERE v.license_plate = @plate", new { plate }, Map);

    public int Insert(Vehicle v, DateTime now)
    {
        db.Execute("INSERT INTO vehicles (license_plate, default_customer_id, last_known_tare_kg, notes, created_at) VALUES (@LicensePlate, @DefaultCustomerId, @LastKnownTareKg, @Notes, @now)",
            new { v.LicensePlate, v.DefaultCustomerId, v.LastKnownTareKg, v.Notes, now });
        return (int)db.LastInsertRowId();
    }

    public void Update(Vehicle v) => db.Execute(
        "UPDATE vehicles SET license_plate = @LicensePlate, default_customer_id = @DefaultCustomerId, last_known_tare_kg = @LastKnownTareKg, notes = @Notes WHERE id = @Id",
        new { v.LicensePlate, v.DefaultCustomerId, v.LastKnownTareKg, v.Notes, v.Id });

    public void UpdateTare(int vehicleId, double tareKg) =>
        db.Execute("UPDATE vehicles SET last_known_tare_kg = @tareKg WHERE id = @vehicleId", new { tareKg, vehicleId });

    public int CountTickets(int vehicleId) => (int)db.ScalarLong("SELECT COUNT(*) FROM weighing_tickets WHERE vehicle_id = @vehicleId", new { vehicleId });
    public void Delete(int id) => db.Execute("DELETE FROM vehicles WHERE id = @id", new { id });

    static Vehicle Map(SqliteDataReader r) => new()
    {
        Id = Rd.Int(r, "id"), LicensePlate = Rd.Text(r, "license_plate"), DefaultCustomerId = Rd.IntN(r, "default_customer_id"),
        DefaultCustomerName = Rd.Str(r, "default_customer_name"), LastKnownTareKg = Rd.DblN(r, "last_known_tare_kg"),
        Notes = Rd.Str(r, "notes"), CreatedAt = Rd.Str(r, "created_at")
    };
}

internal sealed class LocationRepository : ILocationRepository
{
    readonly Db db;
    public LocationRepository(Db db) { this.db = db; }

    public List<Location> GetAll() => db.Query("SELECT id, name FROM locations ORDER BY name COLLATE NOCASE", null, Map);
    public Location? GetById(int id) => db.QueryOne("SELECT id, name FROM locations WHERE id = @id", new { id }, Map);
    public Location? FindByName(string name) => db.QueryOne("SELECT id, name FROM locations WHERE name = @name", new { name }, Map);

    public int Insert(string name)
    {
        db.Execute("INSERT INTO locations (name) VALUES (@name)", new { name });
        return (int)db.LastInsertRowId();
    }

    public void Rename(int id, string name) => db.Execute("UPDATE locations SET name = @name WHERE id = @id", new { name, id });

    public int CountTickets(int locationId) =>
        (int)db.ScalarLong("SELECT COUNT(*) FROM weighing_tickets WHERE come_from_id = @locationId OR go_from_id = @locationId", new { locationId });

    public void Delete(int id) => db.Execute("DELETE FROM locations WHERE id = @id", new { id });

    static Location Map(SqliteDataReader r) => new() { Id = Rd.Int(r, "id"), Name = Rd.Text(r, "name") };
}

internal sealed class UserRepository : IUserRepository
{
    readonly Db db;
    public UserRepository(Db db) { this.db = db; }

    const string Select = "SELECT id, username, full_name, role, is_active, created_at FROM users";

    public List<UserAccount> GetAll(bool includeInactive) =>
        db.Query(Select + (includeInactive ? "" : " WHERE is_active = 1") + " ORDER BY full_name COLLATE NOCASE", null, Map);

    public UserAccount? GetById(int id) => db.QueryOne(Select + " WHERE id = @id", new { id }, Map);
    public UserAccount? FindByUsername(string username) => db.QueryOne(Select + " WHERE username = @username", new { username }, Map);

    public (UserAccount User, string PasswordHash)? GetCredentials(string username)
    {
        var row = db.QueryOne("SELECT id, username, full_name, role, is_active, created_at, password_hash FROM users WHERE username = @username",
            new { username }, r => new CredentialRow(Map(r), Rd.Text(r, "password_hash")));
        return row == null ? null : (row.User, row.Hash);
    }

    sealed record CredentialRow(UserAccount User, string Hash);

    public int Count() => (int)db.ScalarLong("SELECT COUNT(*) FROM users");
    public int CountByRole(string role) => (int)db.ScalarLong("SELECT COUNT(*) FROM users WHERE role = @role", new { role });
    public int CountActiveAdmins() => (int)db.ScalarLong("SELECT COUNT(*) FROM users WHERE role IN ('ADMIN','SUPERADMIN','AGENT') AND is_active = 1");

    public int Insert(UserAccount u, string passwordHash, DateTime now)
    {
        db.Execute("INSERT INTO users (username, full_name, role, password_hash, is_active, created_at) VALUES (@Username, @FullName, @Role, @passwordHash, @IsActive, @now)",
            new { u.Username, u.FullName, u.Role, passwordHash, u.IsActive, now });
        return (int)db.LastInsertRowId();
    }

    public void Update(UserAccount u) => db.Execute(
        "UPDATE users SET username = @Username, full_name = @FullName, role = @Role, is_active = @IsActive WHERE id = @Id",
        new { u.Username, u.FullName, u.Role, u.IsActive, u.Id });

    public void SetPasswordHash(int id, string passwordHash) =>
        db.Execute("UPDATE users SET password_hash = @passwordHash WHERE id = @id", new { passwordHash, id });

    public void SetActive(int id, bool active) => db.Execute("UPDATE users SET is_active = @active WHERE id = @id", new { active, id });

    static UserAccount Map(SqliteDataReader r) => new()
    {
        Id = Rd.Int(r, "id"), Username = Rd.Text(r, "username"), FullName = Rd.Text(r, "full_name"), Role = Rd.Text(r, "role"),
        IsActive = Rd.Bool(r, "is_active"), CreatedAt = Rd.Str(r, "created_at")
    };
}

internal sealed class CompanySettingsRepository : ICompanySettingsRepository
{
    readonly Db db;
    public CompanySettingsRepository(Db db) { this.db = db; }

    public CompanySettings Get() => db.QueryOne(
        "SELECT id, company_name, location, phone_numbers, weighing_fee_cents, first_ticket_nr, updated_at FROM company_settings WHERE id = 1", null,
        r => new CompanySettings
        {
            Id = 1, CompanyName = Rd.Text(r, "company_name"), Location = Rd.Text(r, "location"), PhoneNumbers = Rd.Text(r, "phone_numbers"),
            WeighingFeeEtb = Rd.Long(r, "weighing_fee_cents") / 100m, FirstTicketNumber = Rd.Int(r, "first_ticket_nr"), UpdatedAt = Rd.Str(r, "updated_at")
        }) ?? new CompanySettings();

    public void Update(CompanySettings s, DateTime now) => db.Execute(
        "UPDATE company_settings SET company_name = @CompanyName, location = @Location, phone_numbers = @PhoneNumbers, " +
        "weighing_fee_cents = @feeCents, first_ticket_nr = @FirstTicketNumber, updated_at = @now WHERE id = 1",
        new { s.CompanyName, s.Location, s.PhoneNumbers, feeCents = (long)Math.Round(s.WeighingFeeEtb * 100m), s.FirstTicketNumber, now });

    public byte[]? GetLogo()
    {
        string? text = db.Scalar("SELECT logo_jpeg_b64 FROM company_settings WHERE id = 1") as string;
        if (string.IsNullOrEmpty(text)) return null;
        try { return Convert.FromBase64String(text); }
        catch (FormatException) { return null; }   // a damaged value prints a receipt without a logo, never no receipt
    }

    public void SetLogo(byte[]? jpeg, DateTime now) => db.Execute(
        "UPDATE company_settings SET logo_jpeg_b64 = @logo, updated_at = @now WHERE id = 1",
        new { logo = jpeg == null || jpeg.Length == 0 ? null : Convert.ToBase64String(jpeg), now });
}

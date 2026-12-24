using Mizan.Core.Domain;

namespace Mizan.Core.Abstractions;

// These interfaces are the ONLY thing the services know about storage.
// The SQLite project implements them; the self-check project implements them in memory.

/// <summary>One unit of work (one transaction). Several repositories can be used together atomically.</summary>
public interface IStoreSession
{
    ITicketRepository Tickets { get; }
    IVehicleRepository Vehicles { get; }
    ICustomerRepository Customers { get; }
    IMaterialRepository Materials { get; }
    ILocationRepository Locations { get; }
    IUserRepository Users { get; }
    ICompanySettingsRepository Company { get; }
    ITruckFeeRepository Fees { get; }
    IActivityRepository Activity { get; }
}

public interface IStore
{
    /// <summary>Runs the work in one transaction: commit when it returns, roll back when it throws.</summary>
    T Run<T>(Func<IStoreSession, T> work);
    void Run(Action<IStoreSession> work);

    /// <summary>
    /// Runs read-only work. It takes no write lock, so searches and lists never wait for (or hold up) a save, and several can run
    /// at once. Writing inside it is refused by the database.
    /// </summary>
    T Read<T>(Func<IStoreSession, T> work);

    /// <summary>Where the data lives (shown in Settings).</summary>
    string Location { get; }
}

public interface ITicketRepository
{
    /// <summary>Inserts the ticket and allocates its number (highest + 1, or the configured first number). Sets Id and TicketNr.</summary>
    void Insert(WeighingTicket ticket, DateTime now);
    WeighingTicket? GetById(int id);
    WeighingTicket? GetByTicketNr(int ticketNr);
    WeighingTicket? GetOpenByVehicle(int vehicleId);
    List<WeighingTicket> GetOpen();
    List<WeighingTicket> Search(TicketFilter filter);
    /// <summary>The same rows as <see cref="Search"/> handed over one at a time while the database reads them (exports of a long history).</summary>
    IEnumerable<WeighingTicket> Stream(TicketFilter filter);
    TicketSummary Summarize(TicketFilter filter);
    int CountAll();
    /// <summary>Tickets that got their 2nd weighing (completed, or voided after completion). The free trial counts these.</summary>
    int CountWeighed();

    /// <summary>2nd weighing. Succeeds only while the ticket is still OPEN.</summary>
    bool Complete(int id, TicketCompletion completion);
    bool UpdateMetadata(WeighingTicket ticket, DateTime now);
    bool Void(int id, string explanation, DateTime now);
}

public interface IVehicleRepository
{
    List<Vehicle> GetAll();
    Vehicle? GetById(int id);
    Vehicle? FindByPlate(string plate);
    int Insert(Vehicle vehicle, DateTime now);
    void Update(Vehicle vehicle);
    void UpdateTare(int vehicleId, double tareKg);
    int CountTickets(int vehicleId);
    void Delete(int id);
}

public interface ICustomerRepository
{
    List<Customer> GetAll(bool includeInactive);
    Customer? GetById(int id);
    Customer? FindByName(string name);
    int Insert(Customer customer, DateTime now);
    void Update(Customer customer);
    void SetActive(int id, bool active);
}

public interface IMaterialRepository
{
    List<Material> GetAll(bool includeInactive);
    Material? GetById(int id);
    Material? FindByName(string name);
    int Insert(Material material, DateTime now);
    void Update(Material material);
    void SetActive(int id, bool active);
}

public interface ILocationRepository
{
    List<Location> GetAll();
    Location? GetById(int id);
    Location? FindByName(string name);
    int Insert(string name);
    void Rename(int id, string name);
    int CountTickets(int locationId);
    void Delete(int id);
}

/// <summary>User accounts. The password hash never leaves this repository except through <see cref="GetCredentials"/>.</summary>
public interface IUserRepository
{
    List<UserAccount> GetAll(bool includeInactive);
    UserAccount? GetById(int id);
    UserAccount? FindByUsername(string username);
    /// <summary>The account together with its stored password hash (for sign-in checks only).</summary>
    (UserAccount User, string PasswordHash)? GetCredentials(string username);
    int Count();
    /// <summary>How many accounts (active or not) have this role.</summary>
    int CountByRole(string role);
    /// <summary>Active accounts with administrator rights (Admin, Super-Admin, Agent).</summary>
    int CountActiveAdmins();
    int Insert(UserAccount user, string passwordHash, DateTime now);
    void Update(UserAccount user);
    void SetPasswordHash(int id, string passwordHash);
    void SetActive(int id, bool active);
}

public interface ICompanySettingsRepository
{
    CompanySettings Get();
    void Update(CompanySettings settings, DateTime now);
    /// <summary>The company's logo (JPEG bytes), or null when none has been chosen.</summary>
    byte[]? GetLogo();
    /// <summary>Stores the logo (JPEG bytes); null removes it.</summary>
    void SetLogo(byte[]? jpeg, DateTime now);
}

/// <summary>The weighing fee of each truck type that has an icon (the "other" fee lives with the company settings).</summary>
public interface ITruckFeeRepository
{
    /// <summary>Truck type code to fee (ETB), for the types with an icon.</summary>
    Dictionary<string, decimal> GetAll();
    void Set(string truckType, decimal fee, DateTime now);
}

/// <summary>The activity log. It can only be added to: the database refuses to change or delete a line.</summary>
public interface IActivityRepository
{
    void Insert(ActivityEntry entry);
    /// <summary>Newest first.</summary>
    List<ActivityEntry> Search(ActivityFilter filter);
    int Count(ActivityFilter filter);
}

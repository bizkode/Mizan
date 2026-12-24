using Mizan.Core.Abstractions;
using Mizan.Core.Common;
using Mizan.Core.Domain;

namespace Mizan.Core.Services;

/// <summary>
/// CRUD + validation for customers, materials, vehicles, locations, users and company settings.
/// Reading is open to everyone; every change needs an active ADMIN
/// (operators only get "quick create" through the weighing screen).
/// </summary>
public sealed class MasterDataService
{
    readonly IStore store;
    readonly IClock clock;
    readonly Func<bool> truckFeesUnlocked;

    /// <param name="truckFeesUnlocked">Asks the licence whether fees by truck type may be changed now (null: always).</param>
    public MasterDataService(IStore store, IClock clock, Func<bool>? truckFeesUnlocked = null)
    {
        this.store = store;
        this.clock = clock;
        this.truckFeesUnlocked = truckFeesUnlocked ?? (() => true);
    }

    /// <summary>Administrator rights: Admin, Super-Admin or Agent.</summary>
    public static void RequireAdmin(UserAccount? actor)
    {
        if (actor == null || !actor.IsActive || !actor.IsAdmin)
            throw new BusinessRuleException("err.admin_required");
    }

    /// <summary>The Super-Admin or the Agent: the only ones who may change the company details and logo printed on receipts.</summary>
    public static void RequireSuperAdmin(UserAccount? actor)
    {
        if (actor == null || !actor.IsActive || !actor.IsSuperAdmin)
            throw new BusinessRuleException("err.super_admin_required");
    }

    /// <summary>Somebody who may create at least one kind of account.</summary>
    public static void RequireUserManager(UserAccount? actor)
    {
        if (actor == null || !actor.IsActive || !actor.CanManageUsers)
            throw new BusinessRuleException("err.admin_required");
    }

    // ---- company settings ---------------------------------------------------
    public CompanySettings GetCompanySettings() => store.Read(s => s.Company.Get());

    public CompanySettings SaveCompanySettings(UserAccount actor, CompanySettings input)
    {
        RequireSuperAdmin(actor);
        input.CompanyName = TextUtil.Clean(input.CompanyName) ?? "";
        input.Location = TextUtil.Clean(input.Location) ?? "";
        input.PhoneNumbers = TextUtil.Clean(input.PhoneNumbers) ?? "";
        if (input.CompanyName.Length == 0) throw new BusinessRuleException("err.company_name_required");
        if (input.Location.Length == 0) throw new BusinessRuleException("err.company_location_required");
        if (input.PhoneNumbers.Length == 0) throw new BusinessRuleException("err.company_phone_required");
        if (input.FirstTicketNumber < 1) throw new BusinessRuleException("err.first_ticket_invalid");

        return store.Run(s =>
        {
            CompanySettings current = s.Company.Get();
            // the numbering start can only change while no ticket exists yet
            if (input.FirstTicketNumber != current.FirstTicketNumber && s.Tickets.CountAll() > 0)
                input.FirstTicketNumber = current.FirstTicketNumber;
            input.WeighingFeeEtb = current.WeighingFeeEtb;   // the fees are changed in one place only: SaveFees

            var changed = new List<string>();
            if (input.CompanyName != current.CompanyName) changed.Add(FieldCodes.CompanyName);
            if (input.Location != current.Location) changed.Add(FieldCodes.CompanyLocation);
            if (input.PhoneNumbers != current.PhoneNumbers) changed.Add(FieldCodes.CompanyPhones);
            if (input.FirstTicketNumber != current.FirstTicketNumber) changed.Add(FieldCodes.FirstTicket);

            DateTime now = clock.Now;
            s.Company.Update(input, now);
            if (changed.Count > 0) ActivityLog.Write(s, now, actor, ActivityActions.CompanyUpdated, null, changed.ToArray());
            return s.Company.Get();
        });
    }

    // ---- company logo ---------------------------------------------------------
    /// <summary>The biggest logo that is stored (after the screen has shrunk it, a logo is normally far smaller).</summary>
    public const int MaxLogoBytes = 1_000_000;

    /// <summary>The logo printed at the top of every receipt (JPEG bytes), or null when the company has none.</summary>
    public byte[]? GetCompanyLogo() => store.Read(s => s.Company.GetLogo());

    /// <summary>Sets (JPEG bytes) or removes (null) the receipt logo. Super-Admin and Agent only; written to the activity log.</summary>
    public void SaveCompanyLogo(UserAccount actor, byte[]? jpeg)
    {
        RequireSuperAdmin(actor);
        if (jpeg != null)
        {
            if (jpeg.Length < 4 || jpeg[0] != 0xFF || jpeg[1] != 0xD8 || jpeg[2] != 0xFF) throw new BusinessRuleException("err.logo_invalid");
            if (jpeg.Length > MaxLogoBytes) throw new BusinessRuleException("err.logo_too_big");
        }
        store.Run(s =>
        {
            DateTime now = clock.Now;
            s.Company.SetLogo(jpeg, now);
            ActivityLog.Write(s, now, actor, ActivityActions.CompanyUpdated, null, new[] { FieldCodes.CompanyLogo });
            return true;
        });
    }

    // ---- weighing fees -------------------------------------------------------
    /// <summary>The biggest fee that can be typed (a typing slip such as an extra zero is refused, not saved).</summary>
    public const decimal MaxFee = 1_000_000m;

    /// <summary>The fee of every truck type.</summary>
    public FeeSchedule GetFeeSchedule() => store.Read(LoadSchedule);

    internal static FeeSchedule LoadSchedule(IStoreSession s)
    {
        Dictionary<string, decimal> fees = s.Fees.GetAll();
        fees[TruckTypes.Other] = s.Company.Get().WeighingFeeEtb;
        foreach (string type in TruckTypes.All) fees.TryAdd(type, 0m);
        return new FeeSchedule(fees);
    }

    /// <summary>
    /// Sets the weighing fee of one or more truck types (type code to ETB). Tickets already completed keep the fee they were
    /// charged; the new fee applies from the next completed ticket. Each changed fee is written to the activity log.
    /// </summary>
    public FeeSchedule SaveFees(UserAccount actor, IReadOnlyDictionary<string, decimal> wanted)
    {
        RequireAdmin(actor);
        foreach (KeyValuePair<string, decimal> kv in wanted)
        {
            if (!TruckTypes.IsKnown(kv.Key)) throw new BusinessRuleException("err.truck_type_invalid");
            if (kv.Value < 0) throw new BusinessRuleException("err.fee_negative");
            if (kv.Value > MaxFee) throw new BusinessRuleException("err.fee_too_big", TextUtil.Money(MaxFee));
        }

        if (!truckFeesUnlocked())
        {
            // fees by truck type are a paid feature; the standard fee ("other") stays editable, so weighing and pricing never stop
            FeeSchedule now = GetFeeSchedule();
            foreach (KeyValuePair<string, decimal> kv in wanted)
                if (kv.Key != TruckTypes.Other && Math.Round(kv.Value, 2, MidpointRounding.AwayFromZero) != now.For(kv.Key))
                    throw new BusinessRuleException("err.feature_locked");
        }

        return store.Run(s =>
        {
            FeeSchedule current = LoadSchedule(s);
            DateTime now = clock.Now;
            foreach (string type in TruckTypes.All)
            {
                if (!wanted.TryGetValue(type, out decimal fee)) continue;
                fee = Math.Round(fee, 2, MidpointRounding.AwayFromZero);
                decimal old = current.For(type);
                if (fee == old) continue;

                if (type == TruckTypes.Other)
                {
                    CompanySettings cs = s.Company.Get();
                    cs.WeighingFeeEtb = fee;
                    s.Company.Update(cs, now);
                }
                else s.Fees.Set(type, fee, now);
                ActivityLog.Write(s, now, actor, ActivityActions.FeeChanged, type, TextUtil.MoneyRaw(old), TextUtil.MoneyRaw(fee));
            }
            return LoadSchedule(s);
        });
    }

    // ---- customers ----------------------------------------------------------
    public List<Customer> GetCustomers(bool includeInactive) => store.Read(s => s.Customers.GetAll(includeInactive));

    public Customer SaveCustomer(UserAccount actor, Customer c)
    {
        RequireAdmin(actor);
        c.Name = TextUtil.Clean(c.Name) ?? "";
        if (c.Name.Length == 0) throw new BusinessRuleException("err.customer_name_required");
        c.Phone = TextUtil.Clean(c.Phone);
        c.TinNumber = TextUtil.Clean(c.TinNumber);
        c.Address = TextUtil.Clean(c.Address);
        return store.Run(s =>
        {
            Customer? same = s.Customers.FindByName(c.Name);
            if (same != null && same.Id != c.Id) throw new BusinessRuleException("err.customer_exists", same.Name);
            int id = c.Id;
            bool isNew = id == 0;
            if (isNew) { c.IsActive = true; id = s.Customers.Insert(c, clock.Now); }
            else s.Customers.Update(c);
            ActivityLog.Write(s, clock.Now, actor, isNew ? ActivityActions.CustomerCreated : ActivityActions.CustomerUpdated, c.Name);
            return s.Customers.GetById(id)!;
        });
    }

    public void SetCustomerActive(UserAccount actor, int id, bool active)
    {
        RequireAdmin(actor);
        store.Run(s =>
        {
            Customer? c = s.Customers.GetById(id);
            s.Customers.SetActive(id, active);
            ActivityLog.Write(s, clock.Now, actor, active ? ActivityActions.CustomerEnabled : ActivityActions.CustomerDisabled, c?.Name ?? "#" + id);
        });
    }

    // ---- materials ----------------------------------------------------------
    public List<Material> GetMaterials(bool includeInactive) => store.Read(s => s.Materials.GetAll(includeInactive));

    public Material SaveMaterial(UserAccount actor, Material m)
    {
        RequireAdmin(actor);
        m.Name = TextUtil.Clean(m.Name) ?? "";
        if (m.Name.Length == 0) throw new BusinessRuleException("err.material_name_required");
        m.Code = TextUtil.Clean(m.Code)?.ToUpperInvariant();   // blank code is stored as NULL, never '' (UNIQUE would clash)
        m.Unit = TextUtil.Clean(m.Unit) ?? "kg";
        return store.Run(s =>
        {
            Material? same = s.Materials.FindByName(m.Name);
            if (same != null && same.Id != m.Id) throw new BusinessRuleException("err.material_exists", same.Name);
            int id = m.Id;
            bool isNew = id == 0;
            if (isNew) { m.IsActive = true; id = s.Materials.Insert(m, clock.Now); }
            else s.Materials.Update(m);
            ActivityLog.Write(s, clock.Now, actor, isNew ? ActivityActions.MaterialCreated : ActivityActions.MaterialUpdated, m.Name);
            return s.Materials.GetById(id)!;
        });
    }

    public void SetMaterialActive(UserAccount actor, int id, bool active)
    {
        RequireAdmin(actor);
        store.Run(s =>
        {
            Material? m = s.Materials.GetById(id);
            s.Materials.SetActive(id, active);
            ActivityLog.Write(s, clock.Now, actor, active ? ActivityActions.MaterialEnabled : ActivityActions.MaterialDisabled, m?.Name ?? "#" + id);
        });
    }

    // ---- vehicles -----------------------------------------------------------
    public List<Vehicle> GetVehicles() => store.Read(s => s.Vehicles.GetAll());

    /// <summary>One truck by its plate (a single indexed lookup, not the whole list).</summary>
    public Vehicle? FindVehicle(string? plate)
    {
        string? p = TextUtil.Plate(plate);
        return p == null ? null : store.Read(s => s.Vehicles.FindByPlate(p));
    }

    public Vehicle SaveVehicle(UserAccount actor, Vehicle v)
    {
        RequireAdmin(actor);
        string? plate = TextUtil.Plate(v.LicensePlate);
        if (plate == null) throw new BusinessRuleException("err.plate_required");
        v.LicensePlate = plate;
        if (v.LastKnownTareKg.HasValue && v.LastKnownTareKg.Value <= 0) v.LastKnownTareKg = null;
        v.Notes = TextUtil.Clean(v.Notes);
        return store.Run(s =>
        {
            Vehicle? same = s.Vehicles.FindByPlate(v.LicensePlate);
            if (same != null && same.Id != v.Id) throw new BusinessRuleException("err.vehicle_exists", same.LicensePlate);
            int id = v.Id;
            bool isNew = id == 0;
            if (isNew) id = s.Vehicles.Insert(v, clock.Now);
            else s.Vehicles.Update(v);
            ActivityLog.Write(s, clock.Now, actor, isNew ? ActivityActions.VehicleCreated : ActivityActions.VehicleUpdated, v.LicensePlate);
            return s.Vehicles.GetById(id)!;
        });
    }

    public void DeleteVehicle(UserAccount actor, int id)
    {
        RequireAdmin(actor);
        store.Run(s =>
        {
            int n = s.Vehicles.CountTickets(id);
            if (n > 0) throw new BusinessRuleException("err.vehicle_has_tickets", n);
            Vehicle? v = s.Vehicles.GetById(id);
            s.Vehicles.Delete(id);
            ActivityLog.Write(s, clock.Now, actor, ActivityActions.VehicleDeleted, v?.LicensePlate ?? "#" + id);
        });
    }

    // ---- locations ----------------------------------------------------------
    public List<Location> GetLocations() => store.Read(s => s.Locations.GetAll());

    public Location SaveLocation(UserAccount actor, Location l)
    {
        RequireAdmin(actor);
        l.Name = TextUtil.Clean(l.Name) ?? "";
        if (l.Name.Length == 0) throw new BusinessRuleException("err.location_name_required");
        return store.Run(s =>
        {
            Location? same = s.Locations.FindByName(l.Name);
            if (same != null && same.Id != l.Id) throw new BusinessRuleException("err.location_exists", same.Name);
            int id = l.Id;
            bool isNew = id == 0;
            if (isNew) id = s.Locations.Insert(l.Name);
            else s.Locations.Rename(id, l.Name);
            ActivityLog.Write(s, clock.Now, actor, isNew ? ActivityActions.LocationCreated : ActivityActions.LocationRenamed, l.Name);
            return s.Locations.GetById(id)!;
        });
    }

    public void DeleteLocation(UserAccount actor, int id)
    {
        RequireAdmin(actor);
        store.Run(s =>
        {
            int n = s.Locations.CountTickets(id);
            if (n > 0) throw new BusinessRuleException("err.location_has_tickets", n);
            Location? l = s.Locations.GetById(id);
            s.Locations.Delete(id);
            ActivityLog.Write(s, clock.Now, actor, ActivityActions.LocationDeleted, l?.Name ?? "#" + id);
        });
    }

    // ---- users --------------------------------------------------------------
    public List<UserAccount> GetUsers(bool includeInactive) => store.Read(s => s.Users.GetAll(includeInactive));

    /// <summary>The accounts this actor may manage: Agent sees Super-Admins, Super-Admin sees Admins and operators, Admin sees operators.</summary>
    public List<UserAccount> GetManageableUsers(UserAccount actor, bool includeInactive)
    {
        RequireUserManager(actor);
        return store.Read(s => s.Users.GetAll(includeInactive)).Where(u => Roles.CanCreate(actor.Role, u.Role)).ToList();
    }

    /// <summary>
    /// Creates a user (password required) or edits one (password only changes when a new one is given).
    /// Only the Agent can create a Super-Admin, only a Super-Admin can create an Admin, an Admin can create operators.
    /// </summary>
    public UserAccount SaveUser(UserAccount actor, UserAccount u, string? newPassword, string? confirm)
    {
        RequireUserManager(actor);
        string? username = TextUtil.Clean(u.Username);
        AuthService.ValidateUsername(username);
        u.Username = username!;
        u.FullName = TextUtil.Clean(u.FullName) ?? "";
        if (u.FullName.Length == 0) throw new BusinessRuleException("err.fullname_required");
        if (!Roles.IsKnown(u.Role)) throw new BusinessRuleException("err.role_invalid");
        if (!Roles.CanCreate(actor.Role, u.Role)) throw new BusinessRuleException("err.role_not_allowed");

        bool isNew = u.Id == 0;
        bool changePassword = isNew || !string.IsNullOrEmpty(newPassword);
        if (changePassword) AuthService.ValidatePassword(newPassword, confirm);

        return store.Run(s =>
        {
            UserAccount? same = s.Users.FindByUsername(u.Username);
            if (same != null && same.Id != u.Id) throw new BusinessRuleException("err.username_exists", same.Username);

            int id = u.Id;
            if (isNew)
            {
                u.IsActive = true;
                id = s.Users.Insert(u, PasswordHasher.Hash(newPassword!), clock.Now);
                ActivityLog.Write(s, clock.Now, actor, ActivityActions.UserCreated, u.Username, u.Role);
            }
            else
            {
                UserAccount? before = s.Users.GetById(id);
                if (before == null) throw new BusinessRuleException("err.user_not_found");
                if (!Roles.CanCreate(actor.Role, before.Role)) throw new BusinessRuleException("err.user_not_allowed");
                if (before.IsAdmin && before.IsActive && !Roles.HasAdminRights(u.Role) && s.Users.CountActiveAdmins() <= 1)
                    throw new BusinessRuleException("err.last_admin_demote");
                u.IsActive = before.IsActive;
                s.Users.Update(u);
                ActivityLog.Write(s, clock.Now, actor, ActivityActions.UserUpdated, u.Username, u.Role);
                if (changePassword)
                {
                    s.Users.SetPasswordHash(id, PasswordHasher.Hash(newPassword!));
                    ActivityLog.Write(s, clock.Now, actor, ActivityActions.PasswordReset, u.Username);
                }
            }
            return s.Users.GetById(id)!;
        });
    }

    public void SetUserActive(UserAccount actor, int id, bool active)
    {
        RequireUserManager(actor);
        store.Run(s =>
        {
            UserAccount? target = s.Users.GetById(id);
            if (target == null) throw new BusinessRuleException("err.user_not_found");
            if (!active && target.Id == actor.Id) throw new BusinessRuleException("err.cannot_disable_self");
            if (!Roles.CanCreate(actor.Role, target.Role)) throw new BusinessRuleException("err.user_not_allowed");
            if (!active && target.IsAdmin && target.IsActive && s.Users.CountActiveAdmins() <= 1)
                throw new BusinessRuleException("err.last_admin_disable");
            s.Users.SetActive(id, active);
            ActivityLog.Write(s, clock.Now, actor, active ? ActivityActions.UserEnabled : ActivityActions.UserDisabled, target.Username);
        });
    }
}

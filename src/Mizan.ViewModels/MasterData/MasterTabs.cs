using System.Collections.ObjectModel;
using System.Globalization;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.MasterData;

public sealed class CustomersTabViewModel : MasterTabViewModel
{
    public override Core.Licensing.PaidFeature? Feature => Core.Licensing.PaidFeature.MasterData;
    Customer? selected;
    string name = "", phone = "", tin = "", address = "";
    bool active = true, showInactive;

    public CustomersTabViewModel(AppSession s) : base(s, "master.customers", "customers") { }

    public BulkObservableCollection<Customer> Items { get; } = new();
    public Customer? Selected { get => selected; set { if (SetProperty(ref selected, value)) Fill(value); } }
    public string Name { get => name; set => SetProperty(ref name, value); }
    public string Phone { get => phone; set => SetProperty(ref phone, value); }
    public string TinNumber { get => tin; set => SetProperty(ref tin, value); }
    public string Address { get => address; set => SetProperty(ref address, value); }
    public bool IsActive { get => active; set => SetProperty(ref active, value); }
    public bool ShowInactive { get => showInactive; set { if (SetProperty(ref showInactive, value)) Load(); } }

    public override void Load()
    {
        int? keep = selected?.Id;
        Items.ReplaceAll(Master.GetCustomers(showInactive));
        selected = Items.FirstOrDefault(c => c.Id == keep);
        OnPropertyChanged(nameof(Selected));
    }

    void Fill(Customer? c)
    {
        Name = c?.Name ?? ""; Phone = c?.Phone ?? ""; TinNumber = c?.TinNumber ?? ""; Address = c?.Address ?? ""; IsActive = c?.IsActive ?? true;
        Message.Clear();
    }

    protected override void StartNew() { Selected = null; Fill(null); }

    protected override void Save()
    {
        var c = new Customer { Id = selected?.Id ?? 0, Name = name, Phone = phone, TinNumber = tin, Address = address, IsActive = active };
        Customer saved = Master.SaveCustomer(Actor, c);
        Load();
        Selected = Items.FirstOrDefault(x => x.Id == saved.Id) ?? saved;
        Saved();
    }
}

public sealed class MaterialsTabViewModel : MasterTabViewModel
{
    public override Core.Licensing.PaidFeature? Feature => Core.Licensing.PaidFeature.MasterData;
    Material? selected;
    string code = "", name = "", unit = "kg";
    bool active = true, showInactive;

    public MaterialsTabViewModel(AppSession s) : base(s, "master.materials", "materials") { }

    public BulkObservableCollection<Material> Items { get; } = new();
    public Material? Selected { get => selected; set { if (SetProperty(ref selected, value)) Fill(value); } }
    public string Code { get => code; set => SetProperty(ref code, value); }
    public string Name { get => name; set => SetProperty(ref name, value); }
    public string Unit { get => unit; set => SetProperty(ref unit, value); }
    public bool IsActive { get => active; set => SetProperty(ref active, value); }
    public bool ShowInactive { get => showInactive; set { if (SetProperty(ref showInactive, value)) Load(); } }

    public override void Load()
    {
        int? keep = selected?.Id;
        Items.ReplaceAll(Master.GetMaterials(showInactive));
        selected = Items.FirstOrDefault(m => m.Id == keep);
        OnPropertyChanged(nameof(Selected));
    }

    void Fill(Material? m)
    {
        Code = m?.Code ?? ""; Name = m?.Name ?? ""; Unit = m?.Unit ?? "kg"; IsActive = m?.IsActive ?? true;
        Message.Clear();
    }

    protected override void StartNew() { Selected = null; Fill(null); }

    protected override void Save()
    {
        var m = new Material { Id = selected?.Id ?? 0, Code = code, Name = name, Unit = unit, IsActive = active };
        Material saved = Master.SaveMaterial(Actor, m);
        Load();
        Selected = Items.FirstOrDefault(x => x.Id == saved.Id) ?? saved;
        Saved();
    }
}

public sealed class VehiclesTabViewModel : MasterTabViewModel
{
    public override Core.Licensing.PaidFeature? Feature => Core.Licensing.PaidFeature.MasterData;
    Vehicle? selected;
    string plate = "", defaultCustomer = "", tare = "", notes = "";

    public VehiclesTabViewModel(AppSession s) : base(s, "master.vehicles", "truck")
    {
        DeleteCommand = new AsyncCommand(DeleteAsync, () => selected != null);
    }

    public BulkObservableCollection<Vehicle> Items { get; } = new();
    public BulkObservableCollection<string> CustomerNames { get; } = new();
    public AsyncCommand DeleteCommand { get; }
    public Vehicle? Selected { get => selected; set { if (SetProperty(ref selected, value)) { Fill(value); DeleteCommand.RaiseCanExecuteChanged(); } } }
    public string Plate { get => plate; set => SetProperty(ref plate, value); }
    public string DefaultCustomer { get => defaultCustomer; set => SetProperty(ref defaultCustomer, value); }
    public string Tare { get => tare; set => SetProperty(ref tare, value); }
    public string Notes { get => notes; set => SetProperty(ref notes, value); }

    public override void Load()
    {
        int? keep = selected?.Id;
        Items.ReplaceAll(Master.GetVehicles());
        CustomerNames.ReplaceAll(Master.GetCustomers(false).Select(c => c.Name));
        selected = Items.FirstOrDefault(v => v.Id == keep);
        OnPropertyChanged(nameof(Selected));
    }

    void Fill(Vehicle? v)
    {
        Plate = v?.LicensePlate ?? "";
        DefaultCustomer = v?.DefaultCustomerName ?? "";
        Tare = v?.LastKnownTareKg is double t ? TextUtil.Kg(t) : "";
        Notes = v?.Notes ?? "";
        Message.Clear();
    }

    protected override void StartNew() { Selected = null; Fill(null); }

    protected override void Save()
    {
        int? customerId = null;
        string? cn = TextUtil.Clean(defaultCustomer);
        if (cn != null)
        {
            var c = Master.GetCustomers(true).FirstOrDefault(x => string.Equals(x.Name, cn, StringComparison.OrdinalIgnoreCase));
            if (c == null) { Message.Error("master.customer_unknown", cn); return; }
            customerId = c.Id;
        }
        double? tareKg = null;
        if (TextUtil.Clean(tare) != null)
        {
            if (!double.TryParse(tare.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double t) || t <= 0)
            { Message.Error("master.tare_invalid"); return; }
            tareKg = t;
        }
        var v = new Vehicle { Id = selected?.Id ?? 0, LicensePlate = plate, DefaultCustomerId = customerId, LastKnownTareKg = tareKg, Notes = notes };
        Vehicle saved = Master.SaveVehicle(Actor, v);
        Load();
        Selected = Items.FirstOrDefault(x => x.Id == saved.Id) ?? saved;
        Saved();
    }

    async Task DeleteAsync()
    {
        if (selected == null) return;
        var tr = Core.Localization.Localizer.Instance;
        bool yes = await Session.Services.Dialogs.ConfirmAsync(tr.Get("master.delete_title"), tr.Format("master.delete_vehicle", selected.LicensePlate), tr.Get("common.yes"), tr.Get("common.no"));
        if (!yes) return;
        Guard(() => { Master.DeleteVehicle(Actor, selected.Id); Load(); StartNew(); Message.Success("master.deleted"); });
    }
}

public sealed class LocationsTabViewModel : MasterTabViewModel
{
    public override Core.Licensing.PaidFeature? Feature => Core.Licensing.PaidFeature.MasterData;
    Location? selected;
    string name = "";

    public LocationsTabViewModel(AppSession s) : base(s, "master.locations", "pin")
    {
        DeleteCommand = new AsyncCommand(DeleteAsync, () => selected != null);
    }

    public BulkObservableCollection<Location> Items { get; } = new();
    public AsyncCommand DeleteCommand { get; }
    public Location? Selected { get => selected; set { if (SetProperty(ref selected, value)) { Name = value?.Name ?? ""; Message.Clear(); DeleteCommand.RaiseCanExecuteChanged(); } } }
    public string Name { get => name; set => SetProperty(ref name, value); }

    public override void Load()
    {
        int? keep = selected?.Id;
        Items.ReplaceAll(Master.GetLocations());
        selected = Items.FirstOrDefault(l => l.Id == keep);
        OnPropertyChanged(nameof(Selected));
    }

    protected override void StartNew() { Selected = null; Name = ""; }

    protected override void Save()
    {
        Location saved = Master.SaveLocation(Actor, new Location { Id = selected?.Id ?? 0, Name = name });
        Load();
        Selected = Items.FirstOrDefault(x => x.Id == saved.Id) ?? saved;
        Saved();
    }

    async Task DeleteAsync()
    {
        if (selected == null) return;
        var tr = Core.Localization.Localizer.Instance;
        bool yes = await Session.Services.Dialogs.ConfirmAsync(tr.Get("master.delete_title"), tr.Format("master.delete_location", selected.Name), tr.Get("common.yes"), tr.Get("common.no"));
        if (!yes) return;
        Guard(() => { Master.DeleteLocation(Actor, selected.Id); Load(); StartNew(); Message.Success("master.deleted"); });
    }
}

public sealed class UsersTabViewModel : MasterTabViewModel
{
    UserAccount? selected;
    string username = "", fullName = "", password = "", confirm = "";
    Choice<string>? role;
    bool showInactive = true;

    public UsersTabViewModel(AppSession s) : base(s, "master.users", "users")
    {
        ToggleActiveCommand = new RelayCommand(() => Guard(ToggleActive), () => selected != null);
        RefreshOnLanguageChange(nameof(ToggleText));
    }

    /// <summary>The kinds of account the signed-in user may create (Agent: Super-Admin; Super-Admin: Admin, Operator; Admin: Operator).</summary>
    public ObservableCollection<Choice<string>> Roles { get; } = new();
    public BulkObservableCollection<UserAccount> Items { get; } = new();
    public RelayCommand ToggleActiveCommand { get; }
    public UserAccount? Selected { get => selected; set { if (SetProperty(ref selected, value)) { Fill(value); ToggleActiveCommand.RaiseCanExecuteChanged(); OnPropertyChanged(nameof(ToggleKey)); OnPropertyChanged(nameof(ToggleText)); OnPropertyChanged(nameof(IsNewUser)); } } }
    public bool IsNewUser => selected == null;
    public string Username { get => username; set => SetProperty(ref username, value); }
    public string FullName { get => fullName; set => SetProperty(ref fullName, value); }
    public Choice<string>? Role { get => role; set => SetProperty(ref role, value); }
    public string Password { get => password; set => SetProperty(ref password, value); }
    public string Confirm { get => confirm; set => SetProperty(ref confirm, value); }
    public bool ShowInactive { get => showInactive; set { if (SetProperty(ref showInactive, value)) Load(); } }

    /// <summary>"Disable account" or "Enable account", depending on the selected user.</summary>
    public string ToggleKey => selected?.IsActive == false ? "master.enable_user" : "master.disable_user";
    public string ToggleText => Core.Localization.Localizer.Instance.Get(ToggleKey);

    void RefreshRoles()
    {
        string? keep = role?.Value;
        Roles.Clear();
        foreach (string r in Core.Domain.Roles.CreatableBy(Session.CurrentUser?.Role))
            Roles.Add(new Choice<string>(r, r switch
            {
                Core.Domain.Roles.SuperAdmin => "role.superadmin",
                Core.Domain.Roles.Admin => "role.admin",
                _ => "role.operator"
            }));
        role = Roles.FirstOrDefault(r => r.Value == keep) ?? Roles.FirstOrDefault();
        OnPropertyChanged(nameof(Role));
    }

    public override void Load()
    {
        RefreshRoles();
        int? keep = selected?.Id;
        Items.ReplaceAll(Master.GetManageableUsers(Actor, showInactive));
        selected = Items.FirstOrDefault(u => u.Id == keep);
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(ToggleKey));
        OnPropertyChanged(nameof(ToggleText));
        OnPropertyChanged(nameof(IsNewUser));
    }

    void Fill(UserAccount? u)
    {
        Username = u?.Username ?? ""; FullName = u?.FullName ?? "";
        Role = Roles.FirstOrDefault(r => r.Value == u?.Role) ?? Roles.FirstOrDefault();
        Password = ""; Confirm = "";
        Message.Clear();
    }

    protected override void StartNew() { Selected = null; Fill(null); }

    protected override void Save()
    {
        if (role == null) { Message.Error("err.role_invalid"); return; }
        var u = new UserAccount { Id = selected?.Id ?? 0, Username = username, FullName = fullName, Role = role.Value, IsActive = selected?.IsActive ?? true };
        UserAccount saved = Master.SaveUser(Actor, u, password, confirm);
        Session.RefreshUser(saved);   // an administrator may have edited their own name
        Load();
        Selected = Items.FirstOrDefault(x => x.Id == saved.Id) ?? saved;
        Saved();
    }

    void ToggleActive()
    {
        if (selected == null) return;
        int id = selected.Id;
        Master.SetUserActive(Actor, id, !selected.IsActive);
        Load();
        Selected = Items.FirstOrDefault(x => x.Id == id);
        Saved();
    }
}

public sealed class CompanyTabViewModel : MasterTabViewModel
{
    static readonly string[] LogoExtensions = { "jpg", "jpeg", "png" };

    string name = "", location = "", phones = "", firstTicket = "1";
    bool canEditFirst = true;
    byte[]? logo;

    public CompanyTabViewModel(AppSession s) : base(s, "master.company", "building")
    {
        ChooseLogoCommand = new AsyncCommand(ChooseLogoAsync);
        RemoveLogoCommand = new RelayCommand(() => Guard(RemoveLogo));
    }

    public string CompanyName { get => name; set => SetProperty(ref name, value); }
    public string Location { get => location; set => SetProperty(ref location, value); }
    public string Phones { get => phones; set => SetProperty(ref phones, value); }
    public string FirstTicket { get => firstTicket; set => SetProperty(ref firstTicket, value); }
    /// <summary>The numbering start can only be changed while no ticket exists (and only by those who may edit the company).</summary>
    public bool CanEditFirstTicket { get => canEditFirst; private set => SetProperty(ref canEditFirst, value); }

    /// <summary>The company name, address, phones and logo are changed by the Super-Admin and the Agent only; an Admin sees them read-only.</summary>
    public bool CanEdit => Session.CurrentUser?.IsSuperAdmin == true;
    public bool IsReadOnly => !CanEdit;

    /// <summary>The receipt logo (JPEG bytes) shown as a preview, or null.</summary>
    public byte[]? Logo { get => logo; private set { if (SetProperty(ref logo, value)) { OnPropertyChanged(nameof(HasLogo)); OnPropertyChanged(nameof(HasNoLogo)); } } }
    public bool HasLogo => logo != null;
    public bool HasNoLogo => logo == null;

    public AsyncCommand ChooseLogoCommand { get; }
    public RelayCommand RemoveLogoCommand { get; }

    public override void Load()
    {
        var c = Master.GetCompanySettings();
        CompanyName = c.CompanyName; Location = c.Location; Phones = c.PhoneNumbers;
        FirstTicket = c.FirstTicketNumber.ToString(CultureInfo.InvariantCulture);
        CanEditFirstTicket = CanEdit && Session.Services.Weighing.Search(new TicketFilter { Limit = 1 }).Count == 0;
        Logo = Master.GetCompanyLogo();
        OnPropertyChanged(nameof(CanEdit)); OnPropertyChanged(nameof(IsReadOnly));
        Message.Clear();
    }

    protected override void StartNew() => Load();

    protected override void Save()
    {
        if (!int.TryParse(firstTicket.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int first)) { Message.Error("err.first_ticket_invalid"); return; }
        Master.SaveCompanySettings(Actor, new CompanySettings { CompanyName = name, Location = location, PhoneNumbers = phones, FirstTicketNumber = first });
        Load();
        Saved();
    }

    async Task ChooseLogoAsync()
    {
        try
        {
            var tr = Core.Localization.Localizer.Instance;
            string? path = await Session.Services.Dialogs.PickOpenFileAsync(tr.Get("master.logo_pick_title"), tr.Get("master.logo_filter"), LogoExtensions);
            if (path == null) return;
            byte[]? jpeg = Session.Services.Logos?.ToReceiptLogo(path);
            if (jpeg == null) { Message.Error("err.logo_invalid"); return; }
            Master.SaveCompanyLogo(Actor, jpeg);
            Logo = Master.GetCompanyLogo();
            Message.Success("master.logo_saved");
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    void RemoveLogo()
    {
        Master.SaveCompanyLogo(Actor, null);
        Logo = null;
        Message.Success("master.logo_removed");
    }
}

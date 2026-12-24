using System.Collections.ObjectModel;
using System.Globalization;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.MasterData;

/// <summary>One line of the fee table: a truck type with its picture, its name and the fee the administrator types for it.</summary>
public sealed class FeeRow : ObservableObject
{
    string text = "0.00";
    bool invalid, locked;

    public FeeRow(string key, System.Windows.Input.ICommand openActivation)
    {
        Key = key;
        OpenCommand = openActivation;
    }

    /// <summary>The fee of this type is a paid feature and the licence does not allow it now: the screen puts a padlock over the box.</summary>
    public bool IsLocked { get => locked; set => SetProperty(ref locked, value); }
    /// <summary>What a click on the padlock does: opens the activation window.</summary>
    public System.Windows.Input.ICommand OpenCommand { get; }

    /// <summary>One of <see cref="TruckTypes"/>; also the name of the picture.</summary>
    public string Key { get; }
    public bool HasImage => Key != TruckTypes.Other;
    public bool HasNoImage => !HasImage;
    /// <summary>Full name of the truck type in the chosen language.</summary>
    public string Name => Localizer.Instance.Get(TruckTypes.NameKey(Key));

    /// <summary>The fee as typed (ETB, for example "250.00").</summary>
    public string Text { get => text; set { if (SetProperty(ref text, value)) Invalid = false; } }
    /// <summary>The typed text is not a number (the box gets a red frame).</summary>
    public bool Invalid { get => invalid; set => SetProperty(ref invalid, value); }

    public void LanguageChanged() => OnPropertyChanged(nameof(Name));
}

/// <summary>
/// "Fees" tab of the Master Data screen: the weighing fee of every truck type. Administrators set the values; every change is
/// written to the activity log (which only the Super-Admin and the Agent can read). A new fee applies from the next completed
/// ticket: tickets already completed keep the fee they were charged.
/// </summary>
public sealed class FeesTabViewModel : MasterTabViewModel
{
    public FeesTabViewModel(AppSession s) : base(s, "master.fees", "receipt")
    {
        foreach (string type in TruckTypes.All) Rows.Add(new FeeRow(type, s.License.OpenCommand));
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            foreach (FeeRow r in Rows) r.LanguageChanged();
        };
        s.License.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Licensing.LicenseViewModel.IsUnlocked)) ApplyLocks(); };
        ApplyLocks();
    }

    /// <summary>
    /// Fees by truck type are a paid feature, but the tab itself is not: the standard fee ("other truck") can always be changed,
    /// because every ticket pays it while the paid fees are locked.
    /// </summary>
    public bool PerTypeLocked => Session.License.IsLocked;

    void ApplyLocks()
    {
        foreach (FeeRow row in Rows) row.IsLocked = PerTypeLocked && row.Key != TruckTypes.Other;
        OnPropertyChanged(nameof(PerTypeLocked));
    }

    /// <summary>The four trucks with an icon, then "other", in the order of the weighing screen.</summary>
    public ObservableCollection<FeeRow> Rows { get; } = new();

    public override void Load()
    {
        FeeSchedule schedule = Master.GetFeeSchedule();
        foreach (FeeRow row in Rows)
        {
            row.Text = schedule.For(row.Key).ToString("0.00", CultureInfo.InvariantCulture);
            row.Invalid = false;
        }
        Message.Clear();
    }

    /// <summary>There is nothing to "add" on this tab: the button re-reads the saved fees.</summary>
    protected override void StartNew() => Load();

    protected override void Save()
    {
        var wanted = new Dictionary<string, decimal>();
        bool allValid = true;
        foreach (FeeRow row in Rows)
        {
            if (row.IsLocked) continue;   // a locked fee cannot be changed: the saved value stays
            if (TryFee(row.Text, out decimal fee)) wanted[row.Key] = fee;
            else { row.Invalid = true; allValid = false; }
        }
        if (!allValid) { Message.Error("master.fee_invalid"); return; }

        Master.SaveFees(Actor, wanted);
        Load();
        Saved();
    }

    /// <summary>Parses "250", "250.5" or "1,250.00" (spaces and thousands commas are ignored). A minus sign is read too, so the service can say "cannot be negative".</summary>
    public static bool TryFee(string? text, out decimal fee)
    {
        string s = (text ?? "").Trim().Replace(" ", "");
        return decimal.TryParse(s, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out fee);
    }
}

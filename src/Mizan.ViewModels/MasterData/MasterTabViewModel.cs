using Mizan.Core.Domain;
using Mizan.Core.Licensing;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.MasterData;

/// <summary>Common part of every tab of the Master Data screen: a list on the left, an edit form on the right, a message line.</summary>
public abstract class MasterTabViewModel : ObservableObject
{
    protected readonly AppSession Session;

    protected MasterTabViewModel(AppSession session, string titleKey, string iconKey)
    {
        Session = session;
        TitleKey = titleKey;
        IconKey = iconKey;
        NewCommand = new RelayCommand(() => { if (Unlocked()) StartNew(); });
        RefreshOnLanguageChange(nameof(Title));
        SaveCommand = new RelayCommand(() => Guard(Save));
        session.License.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Licensing.LicenseViewModel.IsUnlocked)) OnPropertyChanged(nameof(IsLockedNow));
        };
    }

    /// <summary>
    /// The paid feature this tab belongs to, or null when the tab is always available (Users and Company).
    /// While the feature is locked the tab shows a lock over its form, and nothing in it can be saved.
    /// </summary>
    public virtual PaidFeature? Feature => null;
    /// <summary>The tab is a paid one (its tab header shows a small lock while locked).</summary>
    public bool IsPaid => Feature != null;
    public Licensing.LicenseViewModel License => Session.License;
    /// <summary>The tab is paid and the licence does not allow it now: the screen puts the padlock over it.</summary>
    public bool IsLockedNow => IsPaid && Session.License.IsLocked;

    /// <summary>True when the tab may be used now; otherwise the activation window opens.</summary>
    bool Unlocked() => Feature is not PaidFeature f || Session.License.Allow(f);

    public string TitleKey { get; }
    /// <summary>The tab's name in the chosen language.</summary>
    public string Title => Core.Localization.Localizer.Instance.Get(TitleKey);
    public string IconKey { get; }
    public LocalizedMessage Message { get; } = new();
    public RelayCommand NewCommand { get; }
    public RelayCommand SaveCommand { get; }

    protected UserAccount Actor => Session.CurrentUser ?? throw new Core.Common.BusinessRuleException("err.sign_in_first");
    protected Core.Services.MasterDataService Master => Session.Services.Master;

    /// <summary>Re-reads the data from the database.</summary>
    public abstract void Load();
    protected abstract void StartNew();
    protected abstract void Save();

    /// <summary>Runs a database action and shows a business-rule error as a message instead of crashing.</summary>
    protected void Guard(Action action)
    {
        if (!Unlocked()) return;
        try { action(); }
        catch (Exception ex) { Message.Error(ex); }
    }

    protected void Saved() => Message.Success("master.saved");
}

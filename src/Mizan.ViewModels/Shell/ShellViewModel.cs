using System.Collections.ObjectModel;
using Mizan.Core.Common;
using Mizan.Core.Localization;
using Mizan.Core.Settings;
using Mizan.ViewModels.Activity;
using Mizan.ViewModels.Infrastructure;
using Mizan.ViewModels.Login;
using Mizan.ViewModels.MasterData;
using Mizan.ViewModels.Reports;
using Mizan.ViewModels.Settings;
using Mizan.ViewModels.Weighing;

namespace Mizan.ViewModels.Shell;

public enum ShellPage { Weighing, History, MasterData, Settings, Activity }

/// <summary>One entry of the navigation bar.</summary>
public sealed class NavItem : ObservableObject
{
    public ShellPage Page { get; }
    public string TitleKey { get; }
    public string IconKey { get; }
    public NavItem(ShellPage page, string titleKey, string iconKey) { Page = page; TitleKey = titleKey; IconKey = iconKey; }

    /// <summary>The name in the language the user picked.</summary>
    public string Title => Localizer.Instance.Get(TitleKey);
    public void Refresh() => OnPropertyChanged(nameof(Title));
}

/// <summary>
/// The main window after sign-in: navigation bar, header (user, language, theme, clock, connection), and the current page.
/// Administrators see Weighing, Reports, Master data and Settings; operators see Weighing and Reports; the Super-Admin and the Agent also see the Activity log.
/// </summary>
public sealed class ShellViewModel : ObservableObject
{
    readonly AppSession session;
    NavItem? selectedNav;
    object? currentPage;
    string clockText = "", dateText = "";

    public ShellViewModel(AppSession session)
    {
        this.session = session;
        Live = new LiveWeightViewModel(session.Services.Scale, session.Services.Ui);
        Weighing = new WeighingViewModel(session, Live);
        History = new HistoryViewModel(session);
        MasterData = new MasterDataViewModel(session);
        Settings = new SettingsViewModel(session, Live);
        Activity = new ActivityViewModel(session);
        Password = new ChangePasswordViewModel(session);

        NavItems = new ObservableCollection<NavItem>();
        SignOutCommand = new RelayCommand(() => { Settings.FlushPending(); session.License.FlushPending(); SignOutRequested?.Invoke(); });
        ToggleLanguageCommand = new RelayCommand(() => session.SetLanguage(session.Settings.Language == AppLanguage.English ? AppLanguage.Amharic : AppLanguage.English));
        ToggleThemeCommand = new RelayCommand(() => session.SetTheme(session.Settings.Theme == ThemeChoice.Light ? ThemeChoice.Dark : ThemeChoice.Light));
        ShowPasswordCommand = new RelayCommand(() => { Password.Reset(); IsPasswordOpen = true; });
        ClosePasswordCommand = new RelayCommand(() => IsPasswordOpen = false);

        session.SettingsChanged += () =>
        {
            OnPropertyChanged(nameof(LanguageButtonText));
            OnPropertyChanged(nameof(IsDark));
        };
        session.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(UserName));
            OnPropertyChanged(nameof(RoleText));
            OnPropertyChanged(nameof(IsAdmin));
        };
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            OnPropertyChanged(nameof(RoleText));
            foreach (NavItem item in NavItems) item.Refresh();
        };
        Tick();
    }

    public LiveWeightViewModel Live { get; }
    public WeighingViewModel Weighing { get; }
    public HistoryViewModel History { get; }
    public MasterDataViewModel MasterData { get; }
    public SettingsViewModel Settings { get; }
    /// <summary>What the administrators did (Super-Admin and Agent only).</summary>
    public ActivityViewModel Activity { get; }
    public ChangePasswordViewModel Password { get; }
    /// <summary>The licence chip in the sidebar and the activation window.</summary>
    public Licensing.LicenseViewModel License => session.License;

    public ObservableCollection<NavItem> NavItems { get; }
    public RelayCommand SignOutCommand { get; }
    public RelayCommand ToggleLanguageCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand ShowPasswordCommand { get; }
    public RelayCommand ClosePasswordCommand { get; }

    public event Action? SignOutRequested;

    bool passwordOpen;
    public bool IsPasswordOpen { get => passwordOpen; set => SetProperty(ref passwordOpen, value); }

    // ---------------------------------------------------------------- header
    public string UserName => session.UserDisplay;
    public string RoleText => session.CurrentUser == null ? "" : Mizan.Core.Reports.TicketLabels.Role(Localizer.Instance, session.CurrentUser.Role);
    public bool IsAdmin => session.IsAdmin;
    public bool IsDark => session.Settings.Theme == ThemeChoice.Dark;
    /// <summary>The button shows the language you can switch TO, written in that language.</summary>
    public string LanguageButtonText => session.Settings.Language == AppLanguage.English ? "አማርኛ" : "English";
    /// <summary>Company time (GMT+3), 12-hour clock: "09:56:31 PM".</summary>
    public string ClockText { get => clockText; private set => SetProperty(ref clockText, value); }
    public string DateText { get => dateText; private set => SetProperty(ref dateText, value); }

    // ---------------------------------------------------------------- navigation
    public NavItem? SelectedNav
    {
        get => selectedNav;
        set { if (SetProperty(ref selectedNav, value) && value != null) Navigate(value.Page); }
    }

    public object? CurrentPage { get => currentPage; private set => SetProperty(ref currentPage, value); }

    /// <summary>Builds the navigation bar for the signed-in user and opens the first page. Call after sign-in.</summary>
    public void Start()
    {
        NavItems.Clear();
        NavItems.Add(new NavItem(ShellPage.Weighing, "nav.weighing", "scale"));
        NavItems.Add(new NavItem(ShellPage.History, "nav.reports", "chart"));
        if (session.IsAdmin)
        {
            NavItems.Add(new NavItem(ShellPage.MasterData, "nav.master", "database"));
            NavItems.Add(new NavItem(ShellPage.Settings, "nav.settings", "settings"));
        }
        if (session.IsSuperAdmin) NavItems.Add(new NavItem(ShellPage.Activity, "nav.activity", "log"));
        selectedNav = null;
        SelectedNav = NavItems[0];
        OnPropertyChanged(nameof(UserName));
        OnPropertyChanged(nameof(RoleText));
        OnPropertyChanged(nameof(IsAdmin));
        OnPropertyChanged(nameof(LanguageButtonText));
        OnPropertyChanged(nameof(IsDark));
    }

    public void Navigate(ShellPage page)
    {
        Weighing.IsActivePage = page == ShellPage.Weighing;
        Settings.IsActivePage = page == ShellPage.Settings;
        try
        {
            switch (page)
            {
                case ShellPage.Weighing: Weighing.Reload(); CurrentPage = Weighing; break;
                case ShellPage.History: History.Load(); CurrentPage = History; break;
                case ShellPage.MasterData: MasterData.Load(); CurrentPage = MasterData; break;
                case ShellPage.Settings: CurrentPage = Settings; break;
                case ShellPage.Activity: Activity.Load(); CurrentPage = Activity; break;
            }
        }
        catch (Exception ex) { Weighing.Message.Error(ex); }
    }

    /// <summary>Called by the window's timer: once a second for the clock, about ten times a second for the live weight.</summary>
    public void Tick()
    {
        DateTime now = session.Services.Clock.Now;
        ClockText = TimeFormat.Clock(now);
        DateText = TimeFormat.Date(now);
        session.License.Tick();
    }

    public void TickLive()
    {
        Live.Tick();
        Settings.Tick();   // number boxes on the settings screen are saved after a short typing pause
        History.Tick();    // the reports list follows the filter boxes after a short typing pause
        Activity.Tick();   // so does the activity log
        Weighing.Tick();   // the success animation hides itself after a moment
        session.License.TickLive();   // the Agent's trial boxes are saved after a typing pause
    }

    /// <summary>The user signed out: leave nothing of their session on screen.</summary>
    public void Reset()
    {
        Weighing.IsActivePage = false;
        Settings.IsActivePage = false;
        Weighing.ClearForm();
        CurrentPage = null;
        selectedNav = null;
        IsPasswordOpen = false;
        session.License.FlushPending();
        session.License.Close();
    }
}

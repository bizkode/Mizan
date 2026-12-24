using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Settings;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels;

/// <summary>Who is signed in, and the settings of this PC. Shared by all screens.</summary>
public sealed class AppSession : ObservableObject
{
    readonly AppServices services;
    UserAccount? user;
    AppSettings settings;

    public AppSession(AppServices services)
    {
        this.services = services;
        settings = services.SettingsFile.Load();
        Localizer.Instance.Language = settings.Language;
        License = new Licensing.LicenseViewModel(this);
    }

    public AppServices Services => services;

    /// <summary>The licence status, the activation window and the "is this feature unlocked?" question. One for the whole program.</summary>
    public Licensing.LicenseViewModel License { get; }

    public UserAccount? CurrentUser
    {
        get => user;
        private set
        {
            user = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSignedIn));
            OnPropertyChanged(nameof(IsAdmin));
            OnPropertyChanged(nameof(IsSuperAdmin));
            OnPropertyChanged(nameof(IsAgent));
            OnPropertyChanged(nameof(UserDisplay));
        }
    }

    public bool IsSignedIn => user != null;
    /// <summary>Administrator rights (Admin, Super-Admin, Agent).</summary>
    public bool IsAdmin => user?.IsAdmin == true;
    /// <summary>Very detailed reports: Super-Admin and Agent.</summary>
    public bool IsSuperAdmin => user?.IsSuperAdmin == true;
    public bool IsAgent => user?.IsAgent == true;

    /// <summary>"Abebe Kebede" - shown in the header.</summary>
    public string UserDisplay => user?.FullName ?? "";

    public AppSettings Settings => settings;

    /// <summary>Raised after the settings were changed and saved (serial, printing, language, theme).</summary>
    public event Action? SettingsChanged;

    public void SignIn(UserAccount account) => CurrentUser = account;
    public void SignOut() => CurrentUser = null;

    /// <summary>The user was edited by an administrator while signed in (name or role changed).</summary>
    public void RefreshUser(UserAccount fresh)
    {
        if (user != null && user.Id == fresh.Id) CurrentUser = fresh;
    }

    public void SaveSettings(AppSettings newSettings)
    {
        settings = newSettings.Normalize();
        services.SettingsFile.Save(settings);
        Localizer.Instance.Language = settings.Language;
        services.Scale.Apply(settings.Serial, settings.Reading);
        SettingsChanged?.Invoke();
    }

    /// <summary>Language / theme quick switches in the header.</summary>
    public void SetLanguage(AppLanguage language)
    {
        var s = settings.Clone();
        s.Language = language;
        SaveSettings(s);
    }

    public void SetTheme(ThemeChoice theme)
    {
        var s = settings.Clone();
        s.Theme = theme;
        SaveSettings(s);
    }
}

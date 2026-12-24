using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.Login;

/// <summary>
/// The first screen. On a brand-new installation (no users yet) it asks for the first account, the Agent; afterwards it is a
/// normal "name + password" sign-in for every kind of account.
/// </summary>
public sealed class LoginViewModel : ObservableObject
{
    readonly AppSession session;
    string username = "";
    string password = "";
    string confirm = "";
    string fullName = "";
    string firstTicketText = "1";
    bool isFirstRun;
    bool isAgentSetup;
    bool busy;

    public LoginViewModel(AppSession session)
    {
        this.session = session;
        SubmitCommand = new RelayCommand(Submit, () => !busy);
        ToggleLanguageCommand = new RelayCommand(() => session.SetLanguage(session.Settings.Language == AppLanguage.English ? AppLanguage.Amharic : AppLanguage.English));
        RefreshOnLanguageChange(nameof(Title), nameof(SubmitText));
        session.SettingsChanged += () => OnPropertyChanged(nameof(LanguageButtonText));
        Reload();
    }

    public LocalizedMessage Message { get; } = new();
    public RelayCommand SubmitCommand { get; }
    public RelayCommand ToggleLanguageCommand { get; }
    /// <summary>The button always names the OTHER language, written in that language: "አማርኛ" / "English".</summary>
    public string LanguageButtonText => session.Settings.Language == AppLanguage.English ? "አማርኛ" : "English";

    /// <summary>Raised after a successful sign-in (the window then shows the main screen).</summary>
    public event Action? SignedIn;

    /// <summary>True on a clean installation: create the Agent account (and choose the first ticket number) instead of signing in.</summary>
    public bool IsFirstRun { get => isFirstRun; private set { if (SetProperty(ref isFirstRun, value)) RaiseModeChanged(); } }
    /// <summary>True on an updated installation that has users but no Agent yet: create the Agent first, then sign in as usual.</summary>
    public bool IsAgentSetup { get => isAgentSetup; private set { if (SetProperty(ref isAgentSetup, value)) RaiseModeChanged(); } }
    /// <summary>Either kind of "create the Agent account" screen.</summary>
    public bool IsSetup => isFirstRun || isAgentSetup;
    public bool IsSignIn => !IsSetup;
    public string TitleKey => isFirstRun ? "login.setup_title" : isAgentSetup ? "login.upgrade_title" : "login.title";
    public string SubmitKey => IsSetup ? "login.create_admin" : "login.sign_in";

    void RaiseModeChanged()
    {
        OnPropertyChanged(nameof(IsSetup)); OnPropertyChanged(nameof(IsSignIn)); OnPropertyChanged(nameof(TitleKey)); OnPropertyChanged(nameof(SubmitKey));
        OnPropertyChanged(nameof(Title)); OnPropertyChanged(nameof(SubmitText));
    }
    /// <summary>Heading and button text in the chosen language (they differ between the first start and normal sign-in).</summary>
    public string Title => Localizer.Instance.Get(TitleKey);
    public string SubmitText => Localizer.Instance.Get(SubmitKey);

    public string Username { get => username; set { SetProperty(ref username, value); Message.Clear(); } }
    public string Password { get => password; set { SetProperty(ref password, value); Message.Clear(); } }
    public string Confirm { get => confirm; set { SetProperty(ref confirm, value); Message.Clear(); } }
    public string FullName { get => fullName; set { SetProperty(ref fullName, value); Message.Clear(); } }
    public string FirstTicketText { get => firstTicketText; set { SetProperty(ref firstTicketText, value); Message.Clear(); } }

    /// <summary>Call again when the login screen is shown (e.g. after sign-out).</summary>
    public void Reload()
    {
        try
        {
            IsFirstRun = session.Services.Auth.NeedsFirstRunSetup();
            IsAgentSetup = session.Services.Auth.NeedsAgentSetup();
        }
        catch (Exception ex) { Message.Error(ex); }
        Password = "";
        Confirm = "";
        Message.Clear();
    }

    void Submit()
    {
        busy = true;
        SubmitCommand.RaiseCanExecuteChanged();
        try
        {
            UserAccount user;
            if (IsFirstRun)
            {
                if (!int.TryParse(firstTicketText.Trim(), out int first) || first < 1) throw new BusinessRuleException("err.first_ticket_invalid");
                user = session.Services.Auth.CreateFirstAgent(fullName, username, password, confirm, first);
            }
            else if (IsAgentSetup) user = session.Services.Auth.CreateAgentForExistingInstallation(fullName, username, password, confirm);
            else user = session.Services.Auth.SignIn(username, password);

            session.SignIn(user);
            Password = "";
            Confirm = "";
            Message.Clear();
            SignedIn?.Invoke();
        }
        catch (Exception ex) { Password = ""; Message.Error(ex); }
        finally
        {
            busy = false;
            SubmitCommand.RaiseCanExecuteChanged();
        }
    }
}

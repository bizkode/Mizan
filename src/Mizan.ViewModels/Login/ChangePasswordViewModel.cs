using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.Login;

/// <summary>"Change my password" - any signed-in user can change their own.</summary>
public sealed class ChangePasswordViewModel : ObservableObject
{
    readonly AppSession session;
    string current = "", newPassword = "", confirm = "";

    public ChangePasswordViewModel(AppSession session)
    {
        this.session = session;
        SaveCommand = new RelayCommand(Save);
    }

    public LocalizedMessage Message { get; } = new();
    public RelayCommand SaveCommand { get; }

    public string Current { get => current; set { SetProperty(ref current, value); Message.Clear(); } }
    public string NewPassword { get => newPassword; set { SetProperty(ref newPassword, value); Message.Clear(); } }
    public string Confirm { get => confirm; set { SetProperty(ref confirm, value); Message.Clear(); } }

    public void Reset() { Current = ""; NewPassword = ""; Confirm = ""; Message.Clear(); }

    void Save()
    {
        try
        {
            if (session.CurrentUser == null) throw new Core.Common.BusinessRuleException("err.sign_in_first");
            session.Services.Auth.ChangeOwnPassword(session.CurrentUser, current, newPassword, confirm);
            Current = ""; NewPassword = ""; Confirm = "";
            Message.Success("password.changed");
        }
        catch (Exception ex) { Message.Error(ex); }
    }
}

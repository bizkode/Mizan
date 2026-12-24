using Mizan.ViewModels.Infrastructure;
using Mizan.ViewModels.Login;
using Mizan.ViewModels.Shell;

namespace Mizan.ViewModels;

/// <summary>
/// What the one and only window shows: the sign-in screen until somebody signs in, then the main screen.
/// The window's timers call <see cref="Tick"/> and <see cref="TickLive"/>; nothing else here is time-driven.
/// </summary>
public sealed class RootViewModel : ObservableObject
{
    readonly AppSession session;
    object current;

    public RootViewModel(AppSession session)
    {
        this.session = session;
        Login = new LoginViewModel(session);
        Shell = new ShellViewModel(session);
        current = Login;

        Login.SignedIn += () => { Shell.Start(); Current = Shell; };
        Shell.SignOutRequested += SignOut;
    }

    public LoginViewModel Login { get; }
    public ShellViewModel Shell { get; }

    /// <summary>Either <see cref="Login"/> or <see cref="Shell"/>; the window picks the matching view.</summary>
    public object Current { get => current; private set { if (SetProperty(ref current, value)) OnPropertyChanged(nameof(IsSignedInScreen)); } }
    public bool IsSignedInScreen => ReferenceEquals(current, Shell);

    /// <summary>Back to the sign-in screen and leave nothing of the previous user on screen.</summary>
    public void SignOut()
    {
        session.SignOut();
        Shell.Reset();
        Login.Username = "";
        Login.FullName = "";
        Login.Reload();
        Current = Login;
    }

    /// <summary>Once a second: the clock.</summary>
    public void Tick()
    {
        if (IsSignedInScreen) Shell.Tick();
    }

    /// <summary>About ten times a second: the live weight (only while the main screen is shown).</summary>
    public void TickLive()
    {
        if (IsSignedInScreen) Shell.TickLive();
    }
}

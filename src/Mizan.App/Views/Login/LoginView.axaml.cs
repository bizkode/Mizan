using Avalonia.Controls;
using Avalonia.Threading;
using Mizan.ViewModels.Login;

namespace Mizan.App.Views.Login;

public partial class LoginView : UserControl
{
    public LoginView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Classes.Set("narrow", e.NewSize.Width < 900);
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(FocusFirstField, DispatcherPriority.Background);
    }

    /// <summary>The cursor starts in the first field that has to be filled.</summary>
    void FocusFirstField()
    {
        bool first = (DataContext as LoginViewModel)?.IsSetup == true;
        this.FindControl<TextBox>(first ? "FullNameBox" : "UsernameBox")?.Focus();
    }
}

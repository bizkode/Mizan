using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Mizan.App.Views.Dialogs;

/// <summary>
/// Message, yes/no question or "type a reason" box. The result is true/false for messages and questions, and the typed text
/// (or null when cancelled) for a text question.
/// </summary>
public partial class DialogWindow : Window
{
    TextBlock messageText = null!;
    TextBox inputBox = null!;
    Button okButton = null!, cancelButton = null!;
    bool asksForText;

    public DialogWindow()
    {
        InitializeComponent();
        messageText = this.FindControl<TextBlock>("MessageText")!;
        inputBox = this.FindControl<TextBox>("InputBox")!;
        okButton = this.FindControl<Button>("OkButton")!;
        cancelButton = this.FindControl<Button>("CancelButton")!;
    }

    public DialogWindow(string title, string message, string okText, string? cancelText, bool askForText) : this()
    {
        Title = title;
        messageText.Text = message;
        okButton.Content = okText;
        cancelButton.Content = cancelText;
        cancelButton.IsVisible = cancelText != null;
        inputBox.IsVisible = askForText;
        asksForText = askForText;
        Opened += (_, _) => Dispatcher.UIThread.Post(() => { if (asksForText) inputBox.Focus(); else okButton.Focus(); });
    }

    void OnOk(object? sender, RoutedEventArgs e)
    {
        if (asksForText) Close(inputBox.Text ?? "");
        else Close(true);
    }

    void OnCancel(object? sender, RoutedEventArgs e)
    {
        if (asksForText) Close((string?)null);
        else Close(false);
    }
}

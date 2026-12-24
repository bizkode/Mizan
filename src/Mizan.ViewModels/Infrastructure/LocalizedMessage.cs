using Mizan.Core.Common;
using Mizan.Core.Localization;

namespace Mizan.ViewModels.Infrastructure;

public enum MessageKind { None, Info, Success, Warning, Error }

/// <summary>
/// A message shown on a screen (an error, a "saved" confirmation). It remembers the translation KEY, not the text, so when the
/// user switches language the message already on screen is re-translated at once.
/// </summary>
public sealed class LocalizedMessage : ObservableObject
{
    string key = "";
    object[] args = Array.Empty<object>();
    MessageKind kind;

    public LocalizedMessage()
    {
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == "Item[]") OnPropertyChanged(nameof(Text));
        };
    }

    public string Text => key.Length == 0 ? "" : Localizer.Instance.Format(key, args);
    public bool IsVisible => key.Length > 0;
    public MessageKind Kind { get => kind; private set => SetProperty(ref kind, value); }
    public bool IsError => kind == MessageKind.Error;
    public bool IsSuccess => kind == MessageKind.Success;
    /// <summary>The icon of the banner: warning triangle, check mark or "i".</summary>
    public string IconKey => kind switch { MessageKind.Error or MessageKind.Warning => "warning", MessageKind.Success => "check", _ => "info" };

    public void Show(MessageKind messageKind, string translationKey, params object[] messageArgs)
    {
        key = translationKey;
        args = messageArgs;
        Kind = messageKind;
        Changed();
    }

    public void Error(string translationKey, params object[] messageArgs) => Show(MessageKind.Error, translationKey, messageArgs);
    public void Success(string translationKey, params object[] messageArgs) => Show(MessageKind.Success, translationKey, messageArgs);
    public void Info(string translationKey, params object[] messageArgs) => Show(MessageKind.Info, translationKey, messageArgs);

    public void Error(BusinessRuleException ex) => Show(MessageKind.Error, ex.Code, ex.Args);

    /// <summary>Shows any exception: business-rule errors in the user's language, anything unexpected as a generic message.</summary>
    public void Error(Exception ex)
    {
        if (ex is BusinessRuleException b) Error(b);
        else Show(MessageKind.Error, "err.unexpected", ex.Message);
    }

    public void Clear()
    {
        key = "";
        args = Array.Empty<object>();
        Kind = MessageKind.None;
        Changed();
    }

    void Changed()
    {
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(IsVisible));
        OnPropertyChanged(nameof(IsError));
        OnPropertyChanged(nameof(IsSuccess));
        OnPropertyChanged(nameof(IconKey));
    }
}

/// <summary>One entry of a drop-down whose text must follow the language (parity names, print modes, ...).</summary>
public sealed class Choice<T> : ObservableObject
{
    readonly string key;
    public T Value { get; }
    public Choice(T value, string translationKey)
    {
        Value = value;
        key = translationKey;
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == "Item[]") OnPropertyChanged(nameof(Text));
        };
    }
    public string Text => Localizer.Instance.Get(key);
    public override string ToString() => Text;
}

using Mizan.Core.Localization;

namespace Mizan.Core.Common;

/// <summary>
/// A rule the operator broke (missing customer, wrong password, ...). It carries a translation KEY plus
/// arguments, so the screen can show it in the language the user picked. <see cref="Message"/> is always English.
/// </summary>
public sealed class BusinessRuleException : Exception
{
    public string Code { get; }
    public object[] Args { get; }

    public BusinessRuleException(string code, params object[] args) : base(code)
    {
        Code = code;
        Args = args;
    }

    public override string Message => Localizer.English.Format(Code, Args);

    /// <summary>The message in the given language (used by dialogs and status lines).</summary>
    public string Translate(ITranslator translator) => translator.Format(Code, Args);
}

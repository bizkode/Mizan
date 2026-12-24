using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Mizan.Core.Localization;

namespace Mizan.App.Infrastructure;

/// <summary>
/// The way every text in a screen is written: <c>Text="{loc:T nav.weighing}"</c>.
/// It binds to the language table, so the text changes the moment the user switches language - no restart, no re-opening.
/// A key that is not in the table shows the key itself (and the self-check program fails), so a gap can never go unnoticed.
/// </summary>
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) { Key = key; }

    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new ReflectionBindingExtension($"[{Key}]")
        {
            Mode = BindingMode.OneWay,
            Source = Localizer.Instance
        };
        return binding.ProvideValue(serviceProvider);
    }
}

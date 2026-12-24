using System.Globalization;
using Mizan.Core.Localization;

namespace Mizan.App.Infrastructure;

/// <summary>
/// Makes the system-drawn parts of the screen (the calendar's month and day names) follow the chosen language.
/// Text that the program formats itself (dates, times, weights) never depends on this: it always uses the fixed
/// formats of <c>TimeFormat</c> / <c>TextUtil</c>.
/// </summary>
public static class UiCulture
{
    public static void Apply(AppLanguage language)
    {
        try
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(language == AppLanguage.Amharic ? "am-ET" : "en-US");
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
            // this Windows has no data for that culture: the calendar keeps English names, everything else is unaffected
        }
    }
}

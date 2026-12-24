namespace Mizan.Core.Localization;

// Small texts that only the screens need (drop-down hints, switches).
public static partial class Strings
{
    static void AddUi(Dictionary<string, (string En, string Am)> t)
    {
        Add(t, "settings.baud_common", "Presets", "ዝርዝር");
    }
}

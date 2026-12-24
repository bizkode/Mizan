namespace Mizan.Scale;

/// <summary>Lists the COM ports Windows reports and decides which one to use when the user has not picked one.</summary>
public static class PortCatalog
{
    /// <summary>Active ports read straight from the registry (includes USB adapters), de-duplicated and sorted COM1, COM2, ... COM10.</summary>
    public static List<string> GetPorts()
    {
        var unique = new HashSet<string>(Win32Serial.GetPortNames(), StringComparer.OrdinalIgnoreCase);
        var list = new List<string>(unique);
        list.Sort(CompareNatural);
        return list;
    }

    public static int CompareNatural(string a, string b)
    {
        int na = Number(a), nb = Number(b);
        int c = na.CompareTo(nb);
        return c != 0 ? c : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
    }

    static int Number(string name)
    {
        int n = 0;
        if (name.StartsWith("COM", StringComparison.OrdinalIgnoreCase)) int.TryParse(name.AsSpan(3), out n);
        return n;
    }

    /// <summary>
    /// The original selection rules, in order: the port asked for, a newly plugged-in adapter, the previous choice,
    /// COM5 (the B3 RS232-USB adapter), the first port that is not COM1, the first port. null when there are no ports.
    /// </summary>
    public static string? Pick(IReadOnlyList<string> ports, string? preferred, string? newlyPlugged, string? previous)
    {
        if (ports.Count == 0) return null;
        bool Has(string? p) => !string.IsNullOrEmpty(p) && ports.Contains(p, StringComparer.OrdinalIgnoreCase);
        string Exact(string p) => ports.First(x => string.Equals(x, p, StringComparison.OrdinalIgnoreCase));

        if (Has(preferred)) return Exact(preferred!);
        if (Has(newlyPlugged)) return Exact(newlyPlugged!);
        if (Has(previous)) return Exact(previous!);
        if (Has("COM5")) return Exact("COM5");
        foreach (string p in ports)
            if (!string.Equals(p, "COM1", StringComparison.OrdinalIgnoreCase)) return p;
        return ports[0];
    }
}

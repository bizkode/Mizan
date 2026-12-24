using System.Globalization;

namespace Mizan.Core.Settings;

/// <summary>Parity, numbered exactly like the Win32 DCB.Parity field.</summary>
public enum SerialParity { None = 0, Odd = 1, Even = 2, Mark = 3, Space = 4 }

/// <summary>Stop bits, numbered exactly like the Win32 DCB.StopBits field (0 = 1, 1 = 1.5, 2 = 2).</summary>
public enum SerialStopBits { One = 0, OnePointFive = 1, Two = 2 }

public enum SerialFlowControl
{
    None,
    /// <summary>Hardware handshake with RTS/CTS.</summary>
    RtsCts,
    /// <summary>Hardware handshake with DTR/DSR.</summary>
    DsrDtr,
    /// <summary>Software handshake with XON/XOFF characters.</summary>
    XonXoff
}

/// <summary>Which modem control lines (DTR, RTS) the program raises after opening the port.</summary>
public enum ModemLines
{
    /// <summary>The original behaviour: try DTR+RTS, then DTR only, then both off - whichever the adapter accepts first.</summary>
    Auto,
    DtrAndRts,
    DtrOnly,
    RtsOnly,
    None
}

/// <summary>
/// Everything that describes the cable to the indicator. The defaults are exactly what the program always used:
/// automatic port, 9600 baud, 8 data bits, no parity, 1 stop bit, no flow control, DTR+RTS first with fall-backs.
/// </summary>
public sealed class SerialSettings
{
    public static readonly int[] CommonBaudRates = { 300, 600, 1200, 2400, 4800, 9600, 14400, 19200, 38400, 57600, 115200, 230400 };
    public static readonly int[] DataBitChoices = { 5, 6, 7, 8 };

    /// <summary>"" = choose automatically (the original port-picking rules).</summary>
    public string PortName { get; set; } = "";
    public int BaudRate { get; set; } = 9600;
    public int DataBits { get; set; } = 8;
    public SerialParity Parity { get; set; } = SerialParity.None;
    public SerialStopBits StopBits { get; set; } = SerialStopBits.One;
    public SerialFlowControl FlowControl { get; set; } = SerialFlowControl.None;
    public ModemLines Lines { get; set; } = ModemLines.Auto;

    public SerialSettings Clone() => (SerialSettings)MemberwiseClone();

    /// <summary>Puts every value into a range the Windows driver accepts (settings files can be edited by hand).</summary>
    public SerialSettings Normalize()
    {
        PortName = (PortName ?? "").Trim();
        if (BaudRate < 110 || BaudRate > 3_000_000) BaudRate = 9600;
        if (DataBits < 5 || DataBits > 8) DataBits = 8;
        if (!Enum.IsDefined(Parity)) Parity = SerialParity.None;
        if (!Enum.IsDefined(StopBits)) StopBits = SerialStopBits.One;
        if (!Enum.IsDefined(FlowControl)) FlowControl = SerialFlowControl.None;
        if (!Enum.IsDefined(Lines)) Lines = ModemLines.Auto;
        // The Windows driver rejects 1.5 stop bits with 6-8 data bits and 2 stop bits with 5 data bits.
        if (DataBits == 5 && StopBits == SerialStopBits.Two) StopBits = SerialStopBits.OnePointFive;
        if (DataBits != 5 && StopBits == SerialStopBits.OnePointFive) StopBits = SerialStopBits.One;
        return this;
    }

    /// <summary>Short text such as "9600 8N1" or "19200 7E2 RTS/CTS".</summary>
    public string Describe()
    {
        char p = Parity switch { SerialParity.Odd => 'O', SerialParity.Even => 'E', SerialParity.Mark => 'M', SerialParity.Space => 'S', _ => 'N' };
        string stop = StopBits switch { SerialStopBits.OnePointFive => "1.5", SerialStopBits.Two => "2", _ => "1" };
        string flow = FlowControl switch
        {
            SerialFlowControl.RtsCts => " RTS/CTS",
            SerialFlowControl.DsrDtr => " DTR/DSR",
            SerialFlowControl.XonXoff => " XON/XOFF",
            _ => ""
        };
        return BaudRate.ToString(CultureInfo.InvariantCulture) + " " + DataBits.ToString(CultureInfo.InvariantCulture) + p + stop + flow;
    }
}

/// <summary>How the program reads the indicator's lines: when a weight counts as stable and when the signal counts as lost.</summary>
public sealed class ScaleReadingSettings
{
    /// <summary>Identical consecutive readings needed before the weight is called stable (when the indicator sends no ST/US flag).</summary>
    public int StableSamples { get; set; } = 3;
    /// <summary>The identical readings must span at least this many seconds.</summary>
    public double StableHoldSeconds { get; set; } = 1.0;
    /// <summary>No new reading for this many seconds = "no signal".</summary>
    public double SignalTimeoutSeconds { get; set; } = 3.0;
    /// <summary>Readings that differ by no more than this many kg still count as the same weight.</summary>
    public double ToleranceKg { get; set; } = 0.0;
    /// <summary>The indicator's PRINT key captures the live weight.</summary>
    public bool PrintKeyCaptures { get; set; } = true;
    /// <summary>The PRINT key must not fire twice within this many seconds (key bounce, repeated frames).</summary>
    public double PrintKeyDebounceSeconds { get; set; } = 3.0;

    public ScaleReadingSettings Clone() => (ScaleReadingSettings)MemberwiseClone();

    public ScaleReadingSettings Normalize()
    {
        StableSamples = Math.Clamp(StableSamples, 1, 50);
        StableHoldSeconds = Math.Clamp(double.IsFinite(StableHoldSeconds) ? StableHoldSeconds : 1.0, 0, 30);
        SignalTimeoutSeconds = Math.Clamp(double.IsFinite(SignalTimeoutSeconds) ? SignalTimeoutSeconds : 3.0, 0.5, 60);
        ToleranceKg = Math.Clamp(double.IsFinite(ToleranceKg) ? ToleranceKg : 0.0, 0, 1000);
        PrintKeyDebounceSeconds = Math.Clamp(double.IsFinite(PrintKeyDebounceSeconds) ? PrintKeyDebounceSeconds : 3.0, 0, 60);
        return this;
    }
}

using Mizan.Core.Settings;

namespace Mizan.Scale;

public enum LinkState
{
    /// <summary>Windows reports no COM port.</summary>
    NoPort,
    /// <summary>Port open, nothing received yet.</summary>
    Listening,
    /// <summary>Port open and lines are arriving.</summary>
    Receiving,
    /// <summary>Another program holds the port.</summary>
    Busy,
    /// <summary>The adapter or driver refused the port (details in <see cref="ScaleStatus.Detail"/>).</summary>
    Error
}

/// <summary>What the status chip on screen shows. Immutable: safe to pass between threads.</summary>
public sealed record ScaleStatus(LinkState State, string PortName, string Detail)
{
    public static ScaleStatus Initial { get; } = new(LinkState.NoPort, "", "");
}

/// <summary>
/// Owns the serial port: opens it with the Win32 layer, keeps it open (watchdog + hot-plug detection), turns received text
/// into weight readings, and tells the rest of the program what happened. Contains no UI code; events arrive on background
/// threads and the screens read <see cref="GetReading"/> on their own timer.
/// </summary>
public sealed class ScaleConnection : IScaleLink, IDisposable
{
    readonly SerialLog log;
    readonly Func<DateTime> utcNow;
    readonly object gate = new();        // connection state (open / close / settings)
    readonly object rxLock = new();      // receive buffer + reading state
    readonly object refreshLock = new(); // one connect / reconnect at a time
    Timer? watchdog;
    bool disposed;

    SerialSettings serial = new();
    ScaleReadingSettings reading = new();

    Win32Serial? port;
    volatile string activePort = "";   // read by the reader thread without taking 'gate' (Close() waits for that thread)
    HashSet<string> knownPorts = new(StringComparer.OrdinalIgnoreCase);
    List<string> portList = new();
    string? lastAutoChoice;
    string? pendingPreferred;
    int retryIntervalMs = 2000;
    DateTime nextAttemptUtc = DateTime.MinValue;

    string rxBuffer = "";
    StableWeightTracker tracker = new();
    string lastRawLine = "";
    long? lastAlibi;
    DateTime lastPrintKeyUtc = DateTime.MinValue;

    ScaleStatus status = ScaleStatus.Initial;

    public event Action<ScaleStatus>? StatusChanged;
    /// <summary>The list of COM ports changed (adapter plugged in or removed).</summary>
    public event Action<IReadOnlyList<string>>? PortsChanged;
    /// <summary>Every received non-empty line (for the serial monitor); second argument = it contained a usable weight.</summary>
    public event Action<string, bool>? LineReceived;
    /// <summary>The indicator's PRINT key was pressed (after debouncing).</summary>
    public event Action? PrintKeyPressed;

    public ScaleConnection(SerialSettings serialSettings, ScaleReadingSettings readingSettings, SerialLog? log = null, Func<DateTime>? utcNow = null)
    {
        this.log = log ?? SerialLog.None;
        this.utcNow = utcNow ?? (() => DateTime.UtcNow);
        serial = serialSettings.Clone().Normalize();
        reading = readingSettings.Clone().Normalize();
        tracker = NewTracker(reading);
    }

    public ScaleStatus Status => Volatile.Read(ref status);
    public IReadOnlyList<string> Ports { get { lock (gate) return portList.ToArray(); } }
    public string ActivePort { get { lock (gate) return activePort; } }
    public SerialSettings CurrentSerial { get { lock (gate) return serial.Clone(); } }

    // ------------------------------------------------------------------ start / settings
    /// <summary>Scans the ports, connects, and starts the watchdog. Call once at start-up (runs in the background).</summary>
    public void Start()
    {
        lock (gate)
        {
            if (disposed || watchdog != null) return;
            watchdog = new Timer(_ => WatchdogTick(), null, 2000, 2000);
        }
        Task.Run(() => Refresh(autoSelectNew: false, forceReopen: true));
    }

    /// <summary>Apply new line / reading settings. The port is reopened only when a line setting actually changed.</summary>
    public void Apply(SerialSettings newSerial, ScaleReadingSettings newReading)
    {
        bool reopen;
        lock (gate)
        {
            var n = newSerial.Clone().Normalize();
            reopen = !SameLine(serial, n);
            serial = n;
            pendingPreferred = null;
        }
        lock (rxLock)
        {
            reading = newReading.Clone().Normalize();
            tracker = NewTracker(reading);
        }
        if (reopen) Task.Run(() => Refresh(autoSelectNew: false, forceReopen: true));
    }

    /// <summary>The "Scan" button: look at the ports again and reconnect.</summary>
    public void Rescan() => Task.Run(() => Refresh(autoSelectNew: true, forceReopen: true));

    static bool SameLine(SerialSettings a, SerialSettings b) =>
        string.Equals(a.PortName, b.PortName, StringComparison.OrdinalIgnoreCase) && a.BaudRate == b.BaudRate &&
        a.DataBits == b.DataBits && a.Parity == b.Parity && a.StopBits == b.StopBits &&
        a.FlowControl == b.FlowControl && a.Lines == b.Lines;

    static StableWeightTracker NewTracker(ScaleReadingSettings r) =>
        new(r.StableSamples, TimeSpan.FromSeconds(r.StableHoldSeconds), TimeSpan.FromSeconds(r.SignalTimeoutSeconds), r.ToleranceKg);

    // ------------------------------------------------------------------ ports and connecting
    void WatchdogTick()
    {
        try
        {
            if (disposed) return;
            if (!Monitor.TryEnter(refreshLock)) return;   // a connect is already in progress
            try
            {
                if (PortListChanged()) { Refresh(autoSelectNew: true, forceReopen: false); return; }

                // A healthy open port is never touched. Reconnect only when the handle died or nothing is open yet.
                bool needReconnect;
                lock (gate)
                {
                    if (disposed) return;
                    needReconnect = port != null ? !port.LooksAlive() : portList.Count > 0;
                }
                if (needReconnect && utcNow() >= nextAttemptUtc) Refresh(autoSelectNew: false, forceReopen: true);
            }
            finally { Monitor.Exit(refreshLock); }
        }
        catch (Exception ex) { log.Write("watchdog: " + ex.Message); }
    }

    bool PortListChanged()
    {
        var now = new HashSet<string>(Win32Serial.GetPortNames(), StringComparer.OrdinalIgnoreCase);
        lock (gate) return !now.SetEquals(knownPorts);
    }

    void Refresh(bool autoSelectNew, bool forceReopen)
    {
        lock (refreshLock) RefreshCore(autoSelectNew, forceReopen);
    }

    void RefreshCore(bool autoSelectNew, bool forceReopen)
    {
        List<string> ports = PortCatalog.GetPorts();
        string? newlyPlugged = null;
        bool listChanged;
        SerialSettings cfg;
        string? target;

        lock (gate)
        {
            if (disposed) return;
            if (autoSelectNew) newlyPlugged = ports.FirstOrDefault(p => !knownPorts.Contains(p));
            listChanged = !ports.SequenceEqual(portList, StringComparer.OrdinalIgnoreCase);
            knownPorts = new HashSet<string>(ports, StringComparer.OrdinalIgnoreCase);
            portList = ports;

            cfg = serial.Clone();
            string? previous = lastAutoChoice ?? (activePort.Length > 0 ? activePort : null);
            // a port chosen by hand wins; "" means automatic
            target = PortCatalog.Pick(ports, string.IsNullOrEmpty(cfg.PortName) ? pendingPreferred : cfg.PortName, newlyPlugged, previous);
            lastAutoChoice = target;

            // Don't tear down a healthy connection just because the port list was rescanned
            bool alive = port != null && port.IsOpen && string.Equals(port.PortName, target, StringComparison.OrdinalIgnoreCase);
            if (!forceReopen && target != null && alive)
            {
                if (listChanged) RaisePorts(ports);
                return;
            }
        }

        if (listChanged) RaisePorts(ports);
        Connect(target, cfg);
    }

    void RaisePorts(IReadOnlyList<string> ports)
    {
        try { PortsChanged?.Invoke(ports); } catch { }
    }

    /// <summary>Closes the old port and opens <paramref name="portName"/> with the given settings, trying the modem-line variants in turn.</summary>
    void Connect(string? portName, SerialSettings cfg)
    {
        lock (gate)
        {
            if (disposed) return;
            ClosePortLocked();

            if (portName == null)
            {
                SetStatus(new ScaleStatus(LinkState.NoPort, "", ""));
                retryIntervalMs = 2000;
                nextAttemptUtc = utcNow().AddMilliseconds(retryIntervalMs);
                return;
            }

            bool busy;
            string detail;
            if (TryOpen(portName, cfg, out detail, out busy))
            {
                activePort = portName;
                lock (rxLock) { rxBuffer = ""; }
                retryIntervalMs = 2000;
                SetStatus(new ScaleStatus(LinkState.Listening, portName, detail));
            }
            else
            {
                activePort = "";
                retryIntervalMs = 5000;   // back off: don't hammer a misbehaving adapter
                SetStatus(new ScaleStatus(busy ? LinkState.Busy : LinkState.Error, portName, detail));
            }
            nextAttemptUtc = utcNow().AddMilliseconds(retryIntervalMs);
        }
    }

    sealed record OpenAttempt(string Name, bool Dtr, bool Rts);

    static IEnumerable<OpenAttempt> AttemptsFor(ModemLines lines) => lines switch
    {
        // ERTERM behaviour first (DTR+RTS on), then DTR only, then both off - for picky USB-RS232 adapters
        ModemLines.Auto => new[] { new OpenAttempt("DTR+RTS on", true, true), new OpenAttempt("DTR on", true, false), new OpenAttempt("DTR/RTS off", false, false) },
        ModemLines.DtrAndRts => new[] { new OpenAttempt("DTR+RTS on", true, true) },
        ModemLines.DtrOnly => new[] { new OpenAttempt("DTR on", true, false) },
        ModemLines.RtsOnly => new[] { new OpenAttempt("RTS on", false, true) },
        _ => new[] { new OpenAttempt("DTR/RTS off", false, false) }
    };

    bool TryOpen(string portName, SerialSettings cfg, out string detail, out bool portBusy)
    {
        detail = "";
        portBusy = false;
        foreach (OpenAttempt a in AttemptsFor(cfg.Lines))
        {
            var sp = new Win32Serial();
            sp.DataReceived += OnSerialData;

            Win32Serial.OpenResult res = sp.Open(portName, cfg, a.Dtr, a.Rts, out string openDetail);
            if (res == Win32Serial.OpenResult.OK)
            {
                port = sp;
                detail = cfg.Describe() + ", " + a.Name;
                log.Write(portName + " @" + cfg.BaudRate + " opened OK [" + openDetail + "]");
                return true;
            }

            sp.DataReceived -= OnSerialData;
            sp.Dispose();
            detail = openDetail;

            if (res == Win32Serial.OpenResult.Busy)
            {
                portBusy = true;   // another program (e.g. ERTERM) owns the port; other settings cannot help
                log.Write(portName + " is in use by another program: " + openDetail);
                return false;
            }
            if (res == Win32Serial.OpenResult.NotFound)
            {
                log.Write(portName + " was not found: " + openDetail);
                return false;
            }
            log.Write(portName + " @" + cfg.BaudRate + " [" + a.Name + "] failed: " + openDetail);
            Thread.Sleep(150);   // let the USB driver settle before the next try
        }
        return false;
    }

    void ClosePortLocked()
    {
        Win32Serial? sp = port;
        port = null;
        activePort = "";
        if (sp == null) return;
        try { sp.DataReceived -= OnSerialData; } catch { }
        try { sp.Dispose(); } catch { }
    }

    void SetStatus(ScaleStatus s)
    {
        ScaleStatus old = Volatile.Read(ref status);
        if (old == s) return;
        Volatile.Write(ref status, s);
        try { StatusChanged?.Invoke(s); } catch { }
    }

    // ------------------------------------------------------------------ receiving
    /// <summary>Runs on the Win32Serial reader thread. Complete lines (ending in CR or LF) are processed; a partial line waits.</summary>
    internal void OnSerialData(string chunk)
    {
        if (string.IsNullOrEmpty(chunk)) return;

        string snapshot;
        lock (rxLock)
        {
            rxBuffer += chunk;
            if (rxBuffer.Length > 2048) rxBuffer = rxBuffer.Substring(rxBuffer.Length - 512);

            int end = Math.Max(rxBuffer.LastIndexOf('\r'), rxBuffer.LastIndexOf('\n'));
            if (end < 0) return;
            snapshot = rxBuffer.Substring(0, end);
            rxBuffer = end + 1 < rxBuffer.Length ? rxBuffer.Substring(end + 1) : "";
        }

        string[] lines = snapshot.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return;

        // Scan ALL lines so a PRINT command is never lost just because a weight line followed it
        bool printRequested = false;
        string? weightLine = null;
        foreach (string ln in lines)
        {
            long? alibi = ScaleProtocol.ExtractAlibi(ln);
            if (alibi.HasValue) lock (rxLock) lastAlibi = alibi;   // remembered until the next capture uses it

            if (ScaleProtocol.IsPrintCommand(ln)) printRequested = true;
            else if (alibi.HasValue) { }                            // an alibi-only line is never a weight
            else if (ln.Trim().Length > 0) weightLine = ln;
        }

        if (weightLine != null) HandleWeightLine(weightLine);
        if (printRequested) HandlePrintKey();
    }

    void HandleWeightLine(string rawLine)
    {
        string trimmed = rawLine.Trim();
        string val = ScaleProtocol.ExtractWeight(rawLine);
        bool valid = val.Length > 0 && ScaleProtocol.TryParseWeightKg(val, out _);

        lock (rxLock)
        {
            // A line with no number in it (e.g. "OL", "ERR") can NOT be captured, so garbage can never end up on a receipt.
            if (valid && ScaleProtocol.TryParseWeightKg(val, out double kg))
            {
                tracker.Push(kg, ScaleProtocol.GetStability(rawLine), utcNow());
                lastRawLine = trimmed;
            }
            else tracker.Invalidate();
        }

        string portName = activePort;
        if (portName.Length > 0)
        {
            ScaleStatus now = Status;
            SetStatus(new ScaleStatus(LinkState.Receiving, portName, now.Detail));
        }
        try { LineReceived?.Invoke(trimmed, valid); } catch { }
    }

    void HandlePrintKey()
    {
        ScaleReadingSettings r;
        lock (rxLock) r = reading;
        if (!r.PrintKeyCaptures) return;

        DateTime now = utcNow();
        lock (rxLock)
        {
            if ((now - lastPrintKeyUtc).TotalSeconds < r.PrintKeyDebounceSeconds) return;   // key bounce / repeated frames
            lastPrintKeyUtc = now;
        }
        try { PrintKeyPressed?.Invoke(); } catch { }
    }

    // ------------------------------------------------------------------ IScaleSource
    public ScaleReading GetReading()
    {
        DateTime now = utcNow();
        lock (rxLock)
        {
            return new ScaleReading
            {
                WeightKg = tracker.Value,
                HasSignal = tracker.HasSignal(now),
                IsStable = tracker.IsStable(now),
                AlibiNr = lastAlibi,
                RawLine = lastRawLine
            };
        }
    }

    public void AcknowledgeCapture() { lock (rxLock) lastAlibi = null; }

    // ------------------------------------------------------------------ shutdown
    public void Dispose()
    {
        Timer? w;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            w = watchdog;
            watchdog = null;
            ClosePortLocked();
        }
        try { w?.Dispose(); } catch { }
    }
}

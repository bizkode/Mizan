namespace Mizan.Scale;

/// <summary>
/// Writes each distinct message once per run to serial_log.txt, so a stubborn adapter can be diagnosed
/// without the file filling up on every reconnect attempt.
/// </summary>
public sealed class SerialLog
{
    readonly string path;
    readonly HashSet<string> seen = new();
    readonly object gate = new();
    readonly Func<DateTime> now;

    public SerialLog(string path, Func<DateTime>? now = null)
    {
        this.path = path;
        this.now = now ?? (() => DateTime.Now);
    }

    public void Write(string message)
    {
        try
        {
            lock (gate)
            {
                if (!seen.Add(message)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                if (File.Exists(path) && new FileInfo(path).Length > 200 * 1024) File.Delete(path);
                File.AppendAllText(path, now().ToString("yyyy-MM-dd hh:mm:ss tt", System.Globalization.CultureInfo.InvariantCulture) + "  " + message + Environment.NewLine);
            }
        }
        catch { /* logging must never break weighing */ }
    }

    /// <summary>A silent log for tests.</summary>
    public static SerialLog None { get; } = new SerialLog(Path.Combine(Path.GetTempPath(), "awb_unused_serial_log.txt"));
}

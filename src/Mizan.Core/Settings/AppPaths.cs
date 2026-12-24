namespace Mizan.Core.Settings;

/// <summary>
/// Where the program keeps its files. One root folder; everything else is derived, so tests can point it at a temp folder.
/// Default root: %ProgramData%\Mizan (the installer creates it and lets every user write to it) -
/// falling back to %LocalAppData% when that folder is not writable. Override with --data "path" or AWB_DATA_DIR.
/// A PC that ran the program under its old name keeps using its old folder (%ProgramData%\AlphaWeighingBridge), so the
/// tickets, the settings and the licence carry on after the update without anything being moved.
/// </summary>
public sealed class AppPaths
{
    public const string FolderName = "Mizan";
    /// <summary>The folder name used before the program was renamed to Mizan.</summary>
    public const string LegacyFolderName = "AlphaWeighingBridge";
    public const string DataDirVariable = "AWB_DATA_DIR";

    public string Root { get; }
    public string DatabaseFile => Path.Combine(Root, "weighbridge.db");
    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string LogsDirectory => Path.Combine(Root, "logs");
    public string SerialLogFile => Path.Combine(LogsDirectory, "serial_log.txt");
    public string ExportsDirectory => Path.Combine(Root, "exports");

    public AppPaths(string root) { Root = root; }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(ExportsDirectory);
    }

    /// <param name="commandLine">Program arguments; "--data &lt;folder&gt;" chooses the data folder.</param>
    public static AppPaths Resolve(string[]? commandLine = null)
    {
        string? fromArgs = null;
        if (commandLine != null)
            for (int i = 0; i < commandLine.Length - 1; i++)
                if (string.Equals(commandLine[i], "--data", StringComparison.OrdinalIgnoreCase)) fromArgs = commandLine[i + 1];

        string? chosen = !string.IsNullOrWhiteSpace(fromArgs) ? fromArgs : Environment.GetEnvironmentVariable(DataDirVariable);
        if (!string.IsNullOrWhiteSpace(chosen)) return new AppPaths(Path.GetFullPath(chosen));

        string shared = FolderIn(Environment.SpecialFolder.CommonApplicationData);
        if (CanWrite(shared)) return new AppPaths(shared);
        return new AppPaths(FolderIn(Environment.SpecialFolder.LocalApplicationData));
    }

    /// <summary>The program's folder inside a Windows folder: "Mizan", or the old name when only that one exists there.</summary>
    public static string FolderIn(Environment.SpecialFolder parent) => ChooseFolder(Environment.GetFolderPath(parent));

    /// <summary>parent\Mizan, unless it does not exist yet while parent\AlphaWeighingBridge does (a PC updated from the old name).</summary>
    public static string ChooseFolder(string parent)
    {
        string current = Path.Combine(parent, FolderName);
        string legacy = Path.Combine(parent, LegacyFolderName);
        return !Directory.Exists(current) && Directory.Exists(legacy) ? legacy : current;
    }

    static bool CanWrite(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            string probe = Path.Combine(folder, ".write_test_" + Environment.ProcessId);
            File.WriteAllText(probe, "x");
            File.Delete(probe);
            return true;
        }
        catch { return false; }
    }
}

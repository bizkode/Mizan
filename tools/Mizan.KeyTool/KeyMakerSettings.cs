using System.Text.Json;

namespace Mizan.KeyTool;

/// <summary>
/// What the key maker remembers between runs: which folder holds the keys and where the program's LicenseKeys.cs is.
/// Kept in %AppData%\Mizan.KeyMaker\settings.json (never next to the private key, never in the program folder).
/// </summary>
public sealed class KeyMakerSettings
{
    public string? KeyFolder { get; set; }
    public string? ProgramKeyFile { get; set; }

    public static string DefaultPath
    {
        get
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string current = Path.Combine(appData, "Mizan.KeyMaker", "settings.json");
            string legacy = Path.Combine(appData, "AlphaWeighingBridge.KeyMaker", "settings.json");   // before the rename
            return !File.Exists(current) && File.Exists(legacy) ? legacy : current;
        }
    }

    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>The saved settings; an empty set when there are none yet or the file is damaged (the key maker then finds everything again).</summary>
    public static KeyMakerSettings Load(string? path = null)
    {
        try
        {
            string file = path ?? DefaultPath;
            if (File.Exists(file)) return JsonSerializer.Deserialize<KeyMakerSettings>(File.ReadAllText(file)) ?? new KeyMakerSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new KeyMakerSettings();
    }

    /// <summary>Saves quietly: the settings are a convenience, so a read-only disk must never stop the seller from making a key.</summary>
    public void Save(string? path = null)
    {
        try
        {
            string file = path ?? DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// The key folder and LicenseKeys.cs to start with: the saved ones (or the default folder) and, when no saved file exists any more,
    /// the one found near the tool or the current folder. Nothing is created on disk here.
    /// </summary>
    public (string Folder, string? Program) Resolve(params string?[] searchFrom)
    {
        string folder = string.IsNullOrWhiteSpace(KeyFolder) ? KeyMaker.DefaultKeyFolder() : KeyFolder;
        string? program = !string.IsNullOrWhiteSpace(ProgramKeyFile) && File.Exists(ProgramKeyFile)
            ? ProgramKeyFile
            : KeyMaker.FindProgramKeyFile(searchFrom);
        return (folder, program);
    }

    /// <summary>The key maker to start with (see <see cref="Resolve"/>).</summary>
    public KeyMaker Open(params string?[] searchFrom)
    {
        (string folder, string? program) = Resolve(searchFrom);
        return new KeyMaker(folder, program);
    }
}

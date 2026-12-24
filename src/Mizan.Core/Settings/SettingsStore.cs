using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mizan.Core.Settings;

/// <summary>Reads and writes settings.json. A missing or damaged file gives the defaults (the damaged file is kept as .bad).</summary>
public sealed class SettingsStore
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    readonly string path;
    public SettingsStore(string path) { this.path = path; }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(path)) return new AppSettings().Normalize();
            string json = File.ReadAllText(path);
            var s = JsonSerializer.Deserialize<AppSettings>(json, Options);
            return (s ?? new AppSettings()).Normalize();
        }
        catch
        {
            try { File.Copy(path, path + ".bad", true); } catch { /* keep going with defaults */ }
            return new AppSettings().Normalize();
        }
    }

    /// <summary>Writes to a temporary file first, then swaps it in, so a power cut can never leave half a file.</summary>
    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings.Normalize(), Options));
        File.Move(tmp, path, true);
    }
}

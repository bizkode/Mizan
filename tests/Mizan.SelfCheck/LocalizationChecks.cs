using System.Text.RegularExpressions;
using Mizan.Core.Localization;

namespace Mizan.SelfCheck;

/// <summary>Every text exists in both languages, placeholders match, and every key used by the code or the screens is defined.</summary>
static class LocalizationChecks
{
    static readonly Regex Placeholder = new(@"\{(\d+)(?:[:,][^}]*)?\}");
    static readonly Regex KeyLiteral = new("\"([a-z][a-z0-9_]*(?:\\.[a-z0-9_]+)+)\"");
    static readonly Regex XamlKey = new(@"\{loc:T\s+(?:Key=)?([A-Za-z0-9_.]+)");
    static readonly string[] FileExtensions = { "pdf", "csv", "json", "db", "log", "jpg", "png", "ttf", "ico", "txt", "axaml", "cs", "exe", "dll", "bak", "iss", "bat" };

    public static void Run(string root)
    {
        Check.Section("Translations");

        Check.Run("table is not empty", () => Assert.True(Strings.Keys.Count() > 300, "only " + Strings.Keys.Count() + " keys"));

        Check.Run("every key has English and Amharic text", () =>
        {
            var bad = Strings.Keys.Where(k => string.IsNullOrWhiteSpace(Strings.Row(k).En) || string.IsNullOrWhiteSpace(Strings.Row(k).Am)).ToList();
            Assert.True(bad.Count == 0, "empty text for: " + string.Join(", ", bad.Take(20)));
        });

        Check.Run("Amharic text really is Ethiopic script (not copied English)", () =>
        {
            var bad = new List<string>();
            foreach (string k in Strings.Keys)
            {
                if (k.StartsWith("lang.", StringComparison.Ordinal)) continue;   // language names are written in their own language on purpose
                var (en, am) = Strings.Row(k);
                bool hasLetters = am.Any(char.IsLetter);
                bool hasEthiopic = am.Any(c => c >= 0x1200 && c <= 0x139F);
                if (hasLetters && !hasEthiopic && !IsLanguageNeutral(am)) bad.Add(k + "=" + am);
            }
            Assert.True(bad.Count == 0, "Amharic column without Ethiopic letters: " + string.Join(" | ", bad.Take(15)));
        });

        Check.Run("{0} placeholders are the same in both languages", () =>
        {
            var bad = new List<string>();
            foreach (string k in Strings.Keys)
            {
                var (en, am) = Strings.Row(k);
                if (!PlaceholderSet(en).SetEquals(PlaceholderSet(am))) bad.Add(k);
            }
            Assert.True(bad.Count == 0, "placeholder mismatch: " + string.Join(", ", bad.Take(20)));
        });

        Check.Run("every text formats without error using sample arguments", () =>
        {
            foreach (string k in Strings.Keys)
            {
                foreach (AppLanguage l in new[] { AppLanguage.English, AppLanguage.Amharic })
                {
                    try { Localizer.For(l).Format(k, 1, 2, 3, 4, 5); }
                    catch (Exception ex) { throw new Exception(k + " (" + l + "): " + ex.Message); }
                }
            }
        });

        Check.Run("no placeholder or developer text left in translations", () =>
        {
            var bad = Strings.Keys.Where(k =>
            {
                var (en, am) = Strings.Row(k);
                string both = en + "|" + am;
                return both.Contains("TODO", StringComparison.OrdinalIgnoreCase) || both.Contains("lorem", StringComparison.OrdinalIgnoreCase)
                    || both.Contains("XXX", StringComparison.Ordinal) || en.Trim() != en || am.Trim() != am;
            }).ToList();
            Assert.True(bad.Count == 0, string.Join(", ", bad));
        });

        Check.Run("unknown key is returned as itself (visible gap, no crash)", () =>
            Assert.Equal("no.such_key", Localizer.English.Get("no.such_key")));

        Check.Run("switching language raises the change notification every binding listens to", () =>
        {
            var l = new Localizer();
            var raised = new List<string>();
            l.PropertyChanged += (_, e) => raised.Add(e.PropertyName ?? "");
            l.Language = AppLanguage.Amharic;
            Assert.True(raised.Contains("Item[]"), "Item[] not raised");
            Assert.NotEqualText(l["nav.weighing"], Localizer.English.Get("nav.weighing"));
        });

        string src = Path.Combine(root, "src");
        if (!Directory.Exists(src)) { Check.Run("source scan skipped (repository folder not found)", () => { }); return; }

        var defined = new HashSet<string>(Strings.Keys, StringComparer.Ordinal);
        var prefixes = defined.Select(k => k.Substring(0, k.IndexOf('.'))).ToHashSet(StringComparer.Ordinal);
        var used = new Dictionary<string, string>(StringComparer.Ordinal);    // key -> first file
        var dynamicPrefixes = new HashSet<string>(StringComparer.Ordinal);

        foreach (string file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories))
        {
            string rel = file.Substring(src.Length + 1).Replace('\\', '/');
            if (rel.Contains("/obj/") || rel.Contains("/bin/")) continue;
            if (rel.StartsWith("Mizan.Core/Localization/Strings", StringComparison.Ordinal)) continue;   // the table itself

            if (file.EndsWith(".cs", StringComparison.Ordinal))
            {
                foreach (Match m in KeyLiteral.Matches(File.ReadAllText(file)))
                {
                    string lit = m.Groups[1].Value;
                    string first = lit.Substring(0, lit.IndexOf('.'));
                    if (!prefixes.Contains(first)) continue;
                    string ext = lit.Substring(lit.LastIndexOf('.') + 1);
                    if (FileExtensions.Contains(ext)) continue;
                    if (!used.ContainsKey(lit)) used[lit] = rel;
                }
                foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"([a-z][a-z0-9_]*(?:\\.[a-z0-9_]+)*\\.)\"\\s*\\+"))
                    dynamicPrefixes.Add(m.Groups[1].Value);
            }
            else if (file.EndsWith(".axaml", StringComparison.Ordinal))
            {
                foreach (Match m in XamlKey.Matches(File.ReadAllText(file)))
                    if (!used.ContainsKey(m.Groups[1].Value)) used[m.Groups[1].Value] = rel;
            }
        }

        Check.Run("every key used in code and screens is defined (" + used.Count + " used)", () =>
        {
            var missing = used.Where(kv => !defined.Contains(kv.Key)).Select(kv => kv.Key + " (" + kv.Value + ")").ToList();
            Assert.True(missing.Count == 0, "undefined keys: " + string.Join("; ", missing.Take(25)));
        });

        var unused = defined.Where(k => !used.ContainsKey(k) && !dynamicPrefixes.Any(p => k.StartsWith(p, StringComparison.Ordinal))).OrderBy(k => k).ToList();
        Console.WriteLine($"  info  {unused.Count} of {defined.Count} defined keys are not referenced by name" +
                          (unused.Count > 0 ? ": " + string.Join(", ", unused.Take(12)) + (unused.Count > 12 ? ", ..." : "") : ""));
    }

    static HashSet<string> PlaceholderSet(string s) => Placeholder.Matches(s).Select(m => m.Groups[1].Value).ToHashSet();

    // units and symbols that are the same in every language (kg, ETB, ...)
    static bool IsLanguageNeutral(string s)
    {
        string t = new string(s.Where(char.IsLetter).ToArray());
        return t.Length <= 4 && t.All(c => c < 0x250);
    }
}

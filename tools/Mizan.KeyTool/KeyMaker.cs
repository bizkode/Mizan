using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Mizan.Core.Common;
using Mizan.Core.Licensing;

namespace Mizan.KeyTool;

/// <summary>
/// The seller's key maker, without any screen. One <see cref="KeyMaker"/> works on one key folder (the private key, the public key
/// and the list of keys sold) and, optionally, on the program's LicenseKeys.cs.
///
///   CheckSetup()    where things stand: no keys / keys but the program does not trust them / ready
///   CreatePair()    the one-time setup: new key pair, and the public half written into LicenseKeys.cs
///   Issue(...)      makes an activation key for a machine code and records it
///   Check(key)      what a key says and whether it is yours
///   History()       the keys sold so far
///
/// The private key stays in the key folder. Nothing here ever sends it anywhere.
/// </summary>
public sealed class KeyMaker
{
    public const string PrivateFileName = "license_private.key", PublicFileName = "license_public.txt", HistoryFileName = "issued_keys.csv";

    /// <summary>Where LicenseKeys.cs lives, counted from the repository folder.</summary>
    public static readonly string ProgramKeyRelativePath = Path.Combine("src", "Mizan.Core", "Licensing", "LicenseKeys.cs");

    static readonly Regex KeyCall = new("Convert\\.FromBase64String\\(\"(?<b64>[^\"]*)\"\\)", RegexOptions.Compiled);
    static readonly Regex DashedMachine = new("(?<![0-9A-Za-z-])[0-9A-Za-z]{5}-[0-9A-Za-z]{5}(?![0-9A-Za-z-])", RegexOptions.Compiled);
    static readonly Regex DashedKey = new("(?<![0-9A-Za-z-])(?:[0-9A-Za-z]{8}-){15}[0-9A-Za-z]{8}(?![0-9A-Za-z-])", RegexOptions.Compiled);

    readonly IClock clock;

    /// <param name="keyFolder">The folder that holds (or will hold) license_private.key.</param>
    /// <param name="programKeyFile">LicenseKeys.cs of the program, or null when it is not known.</param>
    public KeyMaker(string keyFolder, string? programKeyFile = null, IClock? clock = null)
    {
        KeyFolder = Path.GetFullPath(keyFolder);
        ProgramKeyFile = string.IsNullOrWhiteSpace(programKeyFile) ? null : Path.GetFullPath(programKeyFile);
        this.clock = clock ?? new EthiopiaClock();
    }

    public string KeyFolder { get; }
    public string? ProgramKeyFile { get; }
    public string PrivatePath => Path.Combine(KeyFolder, PrivateFileName);
    public string PublicPath => Path.Combine(KeyFolder, PublicFileName);
    public string HistoryPath => Path.Combine(KeyFolder, HistoryFileName);
    public bool HasKeys => File.Exists(PrivatePath);

    /// <summary>Today in Ethiopia (the day a key made now starts).</summary>
    public DateTime Today => clock.Now.Date;

    // ------------------------------------------------------------------ finding things

    /// <summary>The folder proposed for a new key pair: in Documents, outside the program folder, so it is never zipped, committed or copied by accident.</summary>
    public static string DefaultKeyFolder()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(root)) root = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(root)) root = AppContext.BaseDirectory;
        string current = Path.Combine(root, "Mizan Keys");
        string legacy = Path.Combine(root, "AlphaWeighingBridge Keys");   // the folder made before the program was renamed
        return !Directory.Exists(current) && Directory.Exists(legacy) ? legacy : current;
    }

    /// <summary>
    /// Looks for the program's LicenseKeys.cs: in each start folder and in the folders above it (the key maker normally runs from
    /// inside the repository, tools\...\bin\...). A repository folder itself is accepted too. Null when it is nowhere near.
    /// </summary>
    public static string? FindProgramKeyFile(params string?[] startFolders)
    {
        foreach (string? start in startFolders)
        {
            if (string.IsNullOrWhiteSpace(start)) continue;
            string? dir;
            try { dir = Path.GetFullPath(start); } catch (ArgumentException) { continue; }
            for (int up = 0; up < 9 && dir != null; up++, dir = Path.GetDirectoryName(dir))
            {
                string candidate = Path.Combine(dir, ProgramKeyRelativePath);
                if (File.Exists(candidate)) return candidate;
            }
        }
        return null;
    }

    /// <summary>The same as <see cref="FindProgramKeyFile"/> for a folder the seller picked: the repository folder, or the Licensing folder itself.</summary>
    public static string? ProgramKeyFileIn(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return null;
        string direct = Path.Combine(folder, "LicenseKeys.cs");
        if (File.Exists(direct) && KeyCall.Matches(File.ReadAllText(direct)).Count == 1) return Path.GetFullPath(direct);
        string? found = FindProgramKeyFile(folder);
        if (found != null) return found;
        // a folder that holds the repository one level down (e.g. D:\Mizan containing Mizan\src)
        foreach (string sub in Directory.EnumerateDirectories(folder))
        {
            string candidate = Path.Combine(sub, ProgramKeyRelativePath);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    // ------------------------------------------------------------------ keys that already exist

    /// <summary>
    /// Looks for private keys made earlier (the old command-line tool left them next to the program, in tools\...\bin\Debug\..., where a
    /// Clean or rebuild can erase them): in the default key folder, in the start folders and the folders above them, and anywhere under the
    /// repository's tools folder. The key folder of this key maker is not reported. Best first: the keys the program trusts, then the
    /// folder with the longest list of keys made, then the newest.
    /// </summary>
    public IReadOnlyList<FoundKeys> FindExistingKeys(params string?[] startFolders)
    {
        var folders = new List<string>();
        void Add(string? folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return;
            string full;
            try { full = Path.GetFullPath(folder); } catch (ArgumentException) { return; }
            if (string.Equals(full.TrimEnd(Path.DirectorySeparatorChar), KeyFolder.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)) return;
            if (File.Exists(Path.Combine(full, PrivateFileName)) && !folders.Contains(full, StringComparer.OrdinalIgnoreCase)) folders.Add(full);
        }

        Add(DefaultKeyFolder());
        var repositories = new List<string>();
        foreach (string? start in startFolders)
        {
            if (string.IsNullOrWhiteSpace(start)) continue;
            string? dir;
            try { dir = Path.GetFullPath(start); } catch (ArgumentException) { continue; }
            string? keyFile = FindProgramKeyFile(dir);
            if (keyFile != null)
            {
                string? repository = keyFile;
                for (int up = 0; up < 4 && repository != null; up++) repository = Path.GetDirectoryName(repository);   // LicenseKeys.cs > Licensing > Core > src > repository
                if (repository != null && !repositories.Contains(repository, StringComparer.OrdinalIgnoreCase)) repositories.Add(repository);
            }
            for (int up = 0; up < 9 && dir != null; up++, dir = Path.GetDirectoryName(dir)) Add(dir);
        }
        if (ProgramKeyFile != null)
        {
            string? repository = ProgramKeyFile;
            for (int up = 0; up < 4 && repository != null; up++) repository = Path.GetDirectoryName(repository);
            if (repository != null && !repositories.Contains(repository, StringComparer.OrdinalIgnoreCase)) repositories.Add(repository);
        }
        foreach (string repository in repositories)
        {
            string tools = Path.Combine(repository, "tools");
            if (!Directory.Exists(tools)) continue;
            try
            {
                foreach (string file in Directory.EnumerateFiles(tools, PrivateFileName, SearchOption.AllDirectories)) Add(Path.GetDirectoryName(file));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        byte[]? program = null;
        try { if (ProgramKeyFile != null) program = ReadProgramKey(); } catch (KeyToolException) { }

        var found = new List<(FoundKeys Keys, DateTime Written)>();
        foreach (string folder in folders)
        {
            var there = new KeyMaker(folder, null, clock);
            bool matches = false;
            try { matches = program != null && there.PublicKeyOfPrivate().AsSpan().SequenceEqual(program); }
            catch (Exception ex) when (ex is CryptographicException or FormatException or KeyToolException) { continue; }   // not a usable key
            found.Add((new FoundKeys(folder, matches, there.History().Count), File.GetLastWriteTimeUtc(there.PrivatePath)));
        }
        return found.OrderByDescending(f => f.Keys.MatchesProgram).ThenByDescending(f => f.Keys.KeysIssued).ThenByDescending(f => f.Written)
                    .Select(f => f.Keys).ToList();
    }

    /// <summary>
    /// Copies the keys of an earlier setup (the private key, the public key and the list of keys made) into this key folder, so they live in
    /// a safe place from now on. The originals are left where they are. Refuses when this folder already has a private key.
    /// </summary>
    public void AdoptKeys(string fromFolder)
    {
        string from = Path.GetFullPath(fromFolder);
        if (string.Equals(from.TrimEnd(Path.DirectorySeparatorChar), KeyFolder.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            throw new KeyToolException("These keys are already in the key folder.");
        if (!File.Exists(Path.Combine(from, PrivateFileName))) throw new KeyToolException("There is no private key in " + from + ".");
        if (HasKeys) throw new KeyToolException(PrivatePath + " already exists, so nothing was copied over it.");

        Directory.CreateDirectory(KeyFolder);
        foreach (string name in new[] { PrivateFileName, PublicFileName, HistoryFileName })
        {
            string source = Path.Combine(from, name), target = Path.Combine(KeyFolder, name);
            if (!File.Exists(source) || File.Exists(target)) continue;
            File.Copy(source, target);
            File.SetAttributes(target, FileAttributes.Normal);
        }

        try
        {
            byte[] publicKey = PublicKeyOfPrivate();
            if (!File.Exists(PublicPath)) File.WriteAllText(PublicPath, PublicLine(Convert.ToBase64String(publicKey)));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            foreach (string name in new[] { PrivateFileName, PublicFileName, HistoryFileName }) { try { File.Delete(Path.Combine(KeyFolder, name)); } catch (IOException) { } }
            throw new KeyToolException(Path.Combine(from, PrivateFileName) + " is not a usable private key, so nothing was copied.");
        }
    }

    // ------------------------------------------------------------------ the setup

    /// <summary>Where the setup stands. Never throws; the answer says what to do next.</summary>
    public SetupCheck CheckSetup()
    {
        if (!HasKeys)
            return new(SetupState.NoKeys, "Not set up yet",
                "There is no key pair yet. Press Set up now: it makes your private key and puts the matching public key into the program.");

        byte[] mine;
        try { mine = PublicKeyOfPrivate(); }
        catch (Exception ex) when (ex is CryptographicException or FormatException or KeyToolException)
        {
            return new(SetupState.KeysUnreadable, "The private key cannot be read",
                PrivatePath + " is damaged or is not a key file. Restore it from your backup; if you have none, move it away and press Set up now (keys made before stop working).");
        }

        if (ProgramKeyFile == null)
            return new(SetupState.ProgramNotFound, "Keys are ready - program folder not chosen",
                "You can make keys, but I cannot tell whether the program trusts them. Choose the program folder (the one that contains src) to check.");

        byte[] inProgram;
        try { inProgram = ReadProgramKey(); }
        catch (KeyToolException ex) { return new(SetupState.ProgramNotFound, "Keys are ready - program file not usable", ex.Message); }

        if (!inProgram.AsSpan().SequenceEqual(mine))
            return new(SetupState.ProgramMismatch, "The program does not trust these keys yet",
                "LicenseKeys.cs contains another public key, so a key made now would be refused by the program you build from it. Press Fix program, then rebuild.");

        return new(SetupState.Ready, "Ready", "Your keys are in place and the program trusts them.");
    }

    /// <summary>
    /// The one-time setup: makes the key pair in the key folder and, when LicenseKeys.cs is known, writes the public key into it.
    /// Refuses to touch an existing private key (overwriting it would make every key sold so far useless), and checks LicenseKeys.cs
    /// before anything is written so a wrong file never leaves a half-done setup.
    /// </summary>
    public PairResult CreatePair(bool applyToProgram = true)
    {
        if (File.Exists(PrivatePath))
            throw new KeyToolException(PrivatePath + " already exists. Move it away first - overwriting it would make every key you made so far useless.");

        string? program = applyToProgram ? ProgramKeyFile : null;
        if (program != null) ReadProgramKey();   // throws a clear message when it is not LicenseKeys.cs

        Directory.CreateDirectory(KeyFolder);
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        string publicBase64 = Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());
        File.WriteAllText(PrivatePath, ecdsa.ExportPkcs8PrivateKeyPem());
        File.WriteAllText(PublicPath, PublicLine(publicBase64));

        if (program != null) WriteProgramKey(program, publicBase64);
        return new PairResult(PrivatePath, PublicPath, program, program != null);
    }

    /// <summary>Writes the public key that belongs to the private key into LicenseKeys.cs ("Fix program"). Rebuild afterwards.</summary>
    public void ApplyToProgram()
    {
        if (ProgramKeyFile == null) throw new KeyToolException("The program folder is not chosen yet.");
        byte[] mine = PublicKeyOfPrivate();
        ReadProgramKey();
        WriteProgramKey(ProgramKeyFile, Convert.ToBase64String(mine));
        File.WriteAllText(PublicPath, PublicLine(Convert.ToBase64String(mine)));
    }

    /// <summary>Copies the private key, the public key and the list of keys sold into a new, dated folder inside <paramref name="destination"/>.</summary>
    public string BackupTo(string destination)
    {
        if (!HasKeys) throw new KeyToolException("There is nothing to back up yet.");
        if (string.IsNullOrWhiteSpace(destination)) throw new KeyToolException("Choose where the backup goes.");
        string target = Path.Combine(Path.GetFullPath(destination), "Mizan-keys-" + Stamp());
        for (int n = 2; Directory.Exists(target); n++)
            target = Path.Combine(Path.GetFullPath(destination), "Mizan-keys-" + Stamp() + "-" + n);
        if (string.Equals(Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar), KeyFolder.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            throw new KeyToolException("Choose another place - a copy next to the original is not a backup (a USB drive is best).");

        Directory.CreateDirectory(target);
        foreach (string file in new[] { PrivatePath, PublicPath, HistoryPath })
            if (File.Exists(file)) File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        return target;
    }

    string Stamp() => clock.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ making and checking keys

    /// <summary>
    /// The machine code in what the seller typed or pasted: the text itself, or - when the customer's whole e-mail was pasted - the
    /// first XXXXX-XXXXX in it that really is a machine code. Null when there is none.
    /// </summary>
    public static string? FindMachineCode(string? text)
    {
        string? whole = MachineCode.Normalize(text);
        if (whole != null || string.IsNullOrWhiteSpace(text)) return whole;
        foreach (Match m in DashedMachine.Matches(text))
        {
            string? code = MachineCode.Normalize(m.Value);
            if (code != null) return code;
        }
        return null;
    }

    /// <summary>The key in a pasted text: the text itself, or the key inside a whole message. Null when there is none.</summary>
    public static string? FindKey(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (Base32.Normalize(text).Length == (LicenseKeyCodec.PayloadLength + LicenseKeyCodec.SignatureLength) * 8 / 5) return text.Trim();
        Match m = DashedKey.Match(text);
        return m.Success ? m.Value : null;
    }

    /// <summary>Plan lengths: monthly 31 days, annual 366 days (lifetime never ends).</summary>
    public static int DefaultDays(LicensePlan plan) => plan == LicensePlan.Monthly ? 31 : 366;

    /// <summary>
    /// Makes an activation key for the machine code the customer sent. The end date counts from today (Ethiopia time), so make it when
    /// the customer pays. The key is checked against your own public key before it is returned, and written to issued_keys.csv.
    /// </summary>
    public IssuedKey Issue(LicensePlan plan, string? machineText, int? days = null, string? customer = null)
    {
        string? code = FindMachineCode(machineText);
        if (code == null)
            throw new KeyToolException("'" + (machineText ?? "").Trim() + "' is not a machine code. It is 10 letters and digits shown as XXXXX-XXXXX in the customer's activation window.");
        if (days.HasValue && (days < 1 || days > 3660)) throw new KeyToolException("The number of days must be from 1 to 3660.");
        if (!HasKeys) throw new KeyToolException("There is no private key in " + KeyFolder + ". Press Set up now first.");

        byte[] pkcs8 = PemToBytes(File.ReadAllText(PrivatePath));
        DateTime today = clock.Now.Date;
        DateTime? expires = plan == LicensePlan.Lifetime ? null : today.AddDays(days ?? DefaultDays(plan));
        var data = new LicenseKeyData(plan, code, today, expires, NextSerial());

        string key = LicenseKeyCodec.Issue(pkcs8, data);

        // proof before it goes to a customer: your own public key must read the key back exactly
        LicenseKeyData? back = new LicenseKeyCodec(PublicKeyOfPrivate()).TryRead(key);
        if (back == null || back.Serial != data.Serial || back.Plan != plan || back.MachineCode != code)
            throw new KeyToolException("The new key failed its own check, so it was not recorded. Do not send it. Please try again.");

        string who = CleanText(customer);
        File.AppendAllText(HistoryPath, string.Join(",", TimeFormat.Date(today), code, plan, expires.HasValue ? TimeFormat.Date(expires.Value) : "never", data.Serial, key, who) + Environment.NewLine);
        return new IssuedKey(key, data, who);
    }

    /// <summary>What a pasted key says; whether it was signed with your key; and, when it is in the list of keys sold, who it was for.</summary>
    public KeyCheck Check(string? keyText)
    {
        if (string.IsNullOrWhiteSpace(keyText))
            return new KeyCheck(false, null, "Paste a key to check", Array.Empty<string>(), null);

        keyText = FindKey(keyText) ?? keyText;
        LicenseKeyData? data = new LicenseKeyCodec(CheckingKey()).TryRead(keyText);
        if (data == null)
            return new KeyCheck(false, null, "NOT valid",
                new[] { "The key is damaged (a letter lost or changed), or it was not made with this key pair." }, null);

        string normalized = Base32.Normalize(keyText);
        IssuedRecord? record = History().FirstOrDefault(r => Base32.Normalize(r.Key) == normalized);

        int left = data.ExpiresOn.HasValue ? (int)(data.ExpiresOn.Value.Date - clock.Now.Date).TotalDays : int.MaxValue;
        string status = data.ExpiresOn == null ? "Never ends"
            : left >= 0 ? "Works until " + TimeFormat.Date(data.ExpiresOn.Value) + (left == 0 ? " (last day is today)" : " (" + left + " day" + (left == 1 ? "" : "s") + " left)")
            : "Ended on " + TimeFormat.Date(data.ExpiresOn.Value) + " (" + -left + " day" + (left == -1 ? "" : "s") + " ago)";

        var lines = new List<string>
        {
            "Plan     : " + data.Plan,
            "Computer : " + data.MachineCode,
            "Issued   : " + TimeFormat.Date(data.IssuedOn),
            "Status   : " + status,
            "Serial   : " + data.Serial
        };
        if (record != null && record.Customer.Length > 0) lines.Add("Customer : " + record.Customer);
        if (record == null) lines.Add("Note     : this key is not in your list of keys sold (made on another PC or the list was moved).");
        return new KeyCheck(true, data, "Valid key", lines, record);
    }

    // ------------------------------------------------------------------ the list of keys sold

    /// <summary>The keys sold so far, newest first. A damaged line is skipped.</summary>
    public IReadOnlyList<IssuedRecord> History()
    {
        var list = new List<IssuedRecord>();
        if (!File.Exists(HistoryPath)) return list;
        foreach (string line in File.ReadLines(HistoryPath))
        {
            string[] p = line.Split(',');
            if (p.Length < 6 || !uint.TryParse(p[4], out uint serial)) continue;
            list.Add(new IssuedRecord(p[0], p[1], p[2], p[3], serial, p[5], p.Length > 6 ? p[6].Trim() : ""));
        }
        list.Reverse();
        return list;
    }

    uint NextSerial()
    {
        uint last = 0;
        foreach (IssuedRecord r in History()) if (r.Serial > last) last = r.Serial;
        return last + 1;
    }

    // ------------------------------------------------------------------ files and keys

    /// <summary>The public key of the private key in the key folder.</summary>
    public byte[] PublicKeyOfPrivate()
    {
        if (!HasKeys) throw new KeyToolException("There is no private key in " + KeyFolder + ".");
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportPkcs8PrivateKey(PemToBytes(File.ReadAllText(PrivatePath)), out _);
        return ecdsa.ExportSubjectPublicKeyInfo();
    }

    /// <summary>The public key written in the program's LicenseKeys.cs.</summary>
    public byte[] ReadProgramKey()
    {
        if (ProgramKeyFile == null) throw new KeyToolException("The program folder is not chosen yet.");
        if (!File.Exists(ProgramKeyFile)) throw new KeyToolException("LicenseKeys.cs was not found at " + ProgramKeyFile + ".");
        MatchCollection found = KeyCall.Matches(File.ReadAllText(ProgramKeyFile));
        if (found.Count != 1)
            throw new KeyToolException(ProgramKeyFile + " does not look like LicenseKeys.cs (expected exactly one Convert.FromBase64String call).");
        try { return Convert.FromBase64String(found[0].Groups["b64"].Value); }
        catch (FormatException) { throw new KeyToolException("The public key written in " + ProgramKeyFile + " is damaged."); }
    }

    /// <summary>Your own key when you have one; otherwise the one in license_public.txt, the program, or (last) the one this tool was built with.</summary>
    byte[] CheckingKey()
    {
        if (HasKeys) { try { return PublicKeyOfPrivate(); } catch (Exception ex) when (ex is CryptographicException or FormatException) { } }
        if (File.Exists(PublicPath)) { try { return ReadPublicFile(PublicPath); } catch (FormatException) { } }
        if (ProgramKeyFile != null) { try { return ReadProgramKey(); } catch (KeyToolException) { } }
        return LicenseKeys.PublicKey;
    }

    static void WriteProgramKey(string file, string publicBase64) =>
        File.WriteAllText(file, KeyCall.Replace(File.ReadAllText(file), "Convert.FromBase64String(\"" + publicBase64 + "\")"));

    static string PublicLine(string publicBase64) =>
        "public static readonly byte[] PublicKey = Convert.FromBase64String(\"" + publicBase64 + "\");" + Environment.NewLine;

    /// <summary>Reads license_public.txt (the C# line) or a file that holds just the base64 text.</summary>
    public static byte[] ReadPublicFile(string path)
    {
        string text = File.ReadAllText(path);
        int start = text.IndexOf('"'), end = text.LastIndexOf('"');
        return Convert.FromBase64String(start >= 0 && end > start ? text.Substring(start + 1, end - start - 1) : text.Trim());
    }

    static byte[] PemToBytes(string pem)
    {
        var b64 = new StringBuilder();
        foreach (string line in pem.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (!line.StartsWith("-----", StringComparison.Ordinal)) b64.Append(line);
        return Convert.FromBase64String(b64.ToString());
    }

    /// <summary>A customer name for the list: one line, no commas (the list is a comma-separated file).</summary>
    static string CleanText(string? text) =>
        string.IsNullOrWhiteSpace(text) ? "" : Regex.Replace(text.Replace(',', ' ').Trim(), "\\s+", " ");
}

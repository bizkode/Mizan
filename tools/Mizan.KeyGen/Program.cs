using Mizan.Core.Licensing;
using Mizan.KeyTool;

namespace Mizan.KeyGen;

/// <summary>
/// The command-line key tool. The same work is done, with buttons, by the key maker window (tools/Mizan.KeyGen.Ui);
/// both use the Mizan.KeyTool library, so they always agree.
///
///   keygen setup [--keys folder] [--program LicenseKeys.cs]          one time: make the key pair and put the public key into the program
///   keygen status                                                    says whether everything is in place
///   keygen issue --machine XXXXX-XXXXX --plan monthly|annual|lifetime [--days N] [--customer NAME]
///   keygen verify KEY                                                shows what a key says
///   keygen list                                                      the keys sold so far
///
/// Every command finds the key folder and LicenseKeys.cs by itself (the folder used last time, else Documents\Mizan Keys;
/// LicenseKeys.cs from the current folder upwards). --keys and --program override that.
/// </summary>
static class Program
{
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0 || args[0] is "help" or "-h" or "--help" or "/?") return Help();
            string[] rest = args.Skip(1).ToArray();
            return args[0].ToLowerInvariant() switch
            {
                "setup" => Setup(rest),
                "status" => Status(rest),
                "issue" => Issue(rest),
                "verify" => Verify(rest),
                "list" or "history" => List(rest),
                _ => Help()
            };
        }
        catch (Exception ex) when (ex is KeyToolException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("Error: " + ex.Message);
            return 1;
        }
    }

    static int Help()
    {
        Console.WriteLine("""
            Mizan - key tool (seller only, never give this tool to a customer)
            There is also a window for all of this: tools\KeyMaker.bat

              keygen setup [--keys folder] [--program path\to\LicenseKeys.cs]
                  One time. Makes your key pair (license_private.key, license_public.txt) and writes the public key into the program's
                  LicenseKeys.cs. Rebuild the program and the installer afterwards. Keep license_private.key secret and backed up.
              keygen status
                  Says whether the keys exist and whether the program trusts them.
              keygen issue --machine XXXXX-XXXXX --plan monthly|annual|lifetime [--days N] [--customer NAME]
                  Makes an activation key for the machine code the customer sent. --days counts from today
                  (default: monthly 31, annual 366; ignored for lifetime).
              keygen verify KEY
                  Shows what a key says (plan, machine, last day, customer).
              keygen list
                  Shows the keys sold so far (newest first).

              All commands take --keys <folder> (where license_private.key is) and --program <LicenseKeys.cs> when the automatic choice is wrong.
            """);
        return 0;
    }

    // ------------------------------------------------------------------ commands

    static int Setup(string[] args)
    {
        KeyMaker maker = Open(args, remember: true, setup: true);
        PairResult result = maker.CreatePair();
        Console.WriteLine("Private key : " + result.PrivatePath + "   (SECRET - keep it safe, never share it)");
        Console.WriteLine("Public key  : " + result.PublicPath);
        if (result.AppliedToProgram)
            Console.WriteLine("Program     : the public key was written into " + result.ProgramFile + ". Rebuild the program (and the installer) now.");
        else
            Console.WriteLine("Program     : LicenseKeys.cs was not found, so it was not changed. Paste the line from license_public.txt into LicenseKeys.cs yourself, or use the key maker window and choose the program folder.");
        return 0;
    }

    static int Status(string[] args)
    {
        KeyMaker maker = Open(args);
        SetupCheck check = maker.CheckSetup();
        Console.WriteLine(check.Headline);
        Console.WriteLine("  " + check.Detail);
        Console.WriteLine("Key folder : " + maker.KeyFolder);
        Console.WriteLine("Program    : " + (maker.ProgramKeyFile ?? "(not found)"));
        if (check.NeedsProgramFix) Console.WriteLine("Fix        : keygen setup is only for a new pair; use the window's Fix program button, or copy license_public.txt into LicenseKeys.cs.");
        return check.IsReady ? 0 : 2;
    }

    static int Issue(string[] args)
    {
        string? machine = Option(args, "--machine"), planText = Option(args, "--plan");
        if (machine == null || planText == null) { Console.Error.WriteLine("Both --machine and --plan are needed. Try: keygen help"); return 1; }
        LicensePlan plan = planText.ToLowerInvariant() switch
        {
            "monthly" or "month" => LicensePlan.Monthly,
            "annual" or "yearly" or "year" => LicensePlan.Annual,
            "lifetime" or "life" => LicensePlan.Lifetime,
            _ => throw new ArgumentException("--plan must be monthly, annual or lifetime.")
        };
        int? days = null;
        string? daysText = Option(args, "--days");
        if (daysText != null)
        {
            if (!int.TryParse(daysText, out int n)) throw new ArgumentException("--days must be a number from 1 to 3660.");
            days = n;
        }

        KeyMaker maker = Open(args);
        IssuedKey issued = maker.Issue(plan, machine, days, Option(args, "--customer"));

        Console.WriteLine("Machine : " + issued.Data.MachineCode);
        Console.WriteLine("Plan    : " + issued.Data.Plan + (issued.Data.ExpiresOn.HasValue ? "  (works until " + Mizan.Core.Common.TimeFormat.Date(issued.Data.ExpiresOn.Value) + ")" : "  (never expires)"));
        Console.WriteLine("Serial  : " + issued.Data.Serial);
        Console.WriteLine();
        Console.WriteLine(issued.Key);
        Console.WriteLine();
        Console.WriteLine("Send the key above to the customer. They paste it into the activation window.");
        SetupCheck check = maker.CheckSetup();
        if (check.NeedsProgramFix) Console.WriteLine("WARNING: " + check.Detail);
        return 0;
    }

    static int Verify(string[] args)
    {
        string? keyText = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal) && !IsOptionValue(args, a));
        if (keyText == null) { Console.Error.WriteLine("Give the key to check. Try: keygen help"); return 1; }
        KeyCheck check = Open(args).Check(keyText);
        Console.WriteLine(check.Headline);
        foreach (string line in check.Lines) Console.WriteLine("  " + line);
        return check.IsValid ? 0 : 2;
    }

    static int List(string[] args)
    {
        KeyMaker maker = Open(args);
        IReadOnlyList<IssuedRecord> rows = maker.History();
        if (rows.Count == 0) { Console.WriteLine("No keys made yet (" + maker.HistoryPath + ")."); return 0; }
        foreach (IssuedRecord r in rows)
            Console.WriteLine($"#{r.Serial,-4} {r.Date}  {r.Machine}  {r.Plan,-8}  until {r.Ends,-10}  {r.Customer}");
        return 0;
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>The key maker for this run: --keys / --program when given, else what was used last time, else what can be found.</summary>
    static KeyMaker Open(string[] args, bool remember = false, bool setup = false)
    {
        KeyMakerSettings settings = KeyMakerSettings.Load();
        string? keys = Option(args, "--keys"), program = Option(args, "--program");
        if (keys != null) settings.KeyFolder = keys;
        if (program != null)
        {
            if (!File.Exists(program)) throw new FileNotFoundException("--program: file not found: " + Path.GetFullPath(program));
            settings.ProgramKeyFile = program;
        }

        KeyMaker maker = settings.Open(Directory.GetCurrentDirectory(), AppContext.BaseDirectory);
        if (!maker.HasKeys && keys == null)
        {
            // keys made by an earlier version of this tool live next to the program (bin\Debug); say so instead of "no keys"
            FoundKeys? earlier = maker.FindExistingKeys(Directory.GetCurrentDirectory(), AppContext.BaseDirectory).FirstOrDefault();
            if (earlier != null && setup)
                throw new KeyToolException("Keys from an earlier setup exist in " + earlier.Folder + ". Making new keys would stop every key you already made from working. " +
                                           "Use the key maker window (Copy found keys) to move them to a safe folder, or add --keys \"" + earlier.Folder + "\".");
            if (earlier != null)
                Console.Error.WriteLine("Note: keys from an earlier setup exist in " + earlier.Folder + ". Add --keys \"" + earlier.Folder + "\" to use them (the key maker window can copy them to a safe folder).");
        }
        if (remember || keys != null || program != null)
        {
            settings.KeyFolder = maker.KeyFolder;
            settings.ProgramKeyFile = maker.ProgramKeyFile;
            settings.Save();
        }
        return maker;
    }

    static bool IsOptionValue(string[] args, string value)
    {
        int i = Array.IndexOf(args, value);
        return i > 0 && args[i - 1].StartsWith("--", StringComparison.Ordinal);
    }

    static string? Option(string[] args, string name)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }
}

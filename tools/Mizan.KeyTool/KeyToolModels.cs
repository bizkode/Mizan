using Mizan.Core.Common;
using Mizan.Core.Licensing;

namespace Mizan.KeyTool;

/// <summary>A problem the seller can fix; the message says how. Everything else (disk full, no rights) shows the system message.</summary>
public sealed class KeyToolException : Exception
{
    public KeyToolException(string message) : base(message) { }
}

/// <summary>Where the key setup stands. Decides what the key maker window offers first.</summary>
public enum SetupState
{
    /// <summary>No private key yet: the one-time setup has not been done.</summary>
    NoKeys,
    /// <summary>license_private.key exists but cannot be read (damaged or not a key).</summary>
    KeysUnreadable,
    /// <summary>The keys are fine, but LicenseKeys.cs is unknown, so nobody can tell whether the program trusts them.</summary>
    ProgramNotFound,
    /// <summary>The keys are fine, but the program contains a different public key: keys made now would not work in it.</summary>
    ProgramMismatch,
    /// <summary>The keys are fine and the program trusts them.</summary>
    Ready
}

/// <summary>The answer of <see cref="KeyMaker.CheckSetup"/>: a short headline, one sentence of detail, and what is possible.</summary>
public sealed record SetupCheck(SetupState State, string Headline, string Detail)
{
    /// <summary>Keys can be made as soon as the private key is readable (a mismatch is shown as a warning, not a block).</summary>
    public bool CanIssue => State is SetupState.Ready or SetupState.ProgramNotFound or SetupState.ProgramMismatch;
    public bool NeedsSetup => State is SetupState.NoKeys or SetupState.KeysUnreadable;
    public bool NeedsProgramFix => State == SetupState.ProgramMismatch;
    public bool IsReady => State == SetupState.Ready;
}

/// <summary>A folder that already holds a private key (an earlier setup, e.g. made by the old command-line tool).</summary>
/// <param name="MatchesProgram">The program's LicenseKeys.cs holds the public key of exactly this private key.</param>
/// <param name="KeysIssued">How many keys the list in that folder says were made with it.</param>
public sealed record FoundKeys(string Folder, bool MatchesProgram, int KeysIssued);

/// <summary>What <see cref="KeyMaker.CreatePair"/> did.</summary>
public sealed record PairResult(string PrivatePath, string PublicPath, string? ProgramFile, bool AppliedToProgram);

/// <summary>A key that was just made.</summary>
public sealed record IssuedKey(string Key, LicenseKeyData Data, string Customer)
{
    /// <summary>The message the seller sends to the customer (plain text, ready to paste into e-mail or Telegram).</summary>
    public string Message()
    {
        string until = Data.ExpiresOn.HasValue ? "works until " + TimeFormat.Date(Data.ExpiresOn.Value) : "never ends";
        return "Mizan - activation key" + Environment.NewLine +
               "Computer : " + Data.MachineCode + Environment.NewLine +
               "Plan     : " + Data.Plan + " (" + until + ")" + Environment.NewLine +
               "Key      : " + Key + Environment.NewLine + Environment.NewLine +
               "How to use it: open the program, click any locked feature (or the chip in the header), press Paste, then Activate.";
    }
}

/// <summary>One line of issued_keys.csv: a key that was sold.</summary>
public sealed record IssuedRecord(string Date, string Machine, string Plan, string Ends, uint Serial, string Key, string Customer);

/// <summary>What <see cref="KeyMaker.Check"/> found out about a key someone pasted.</summary>
public sealed record KeyCheck(bool IsValid, LicenseKeyData? Data, string Headline, IReadOnlyList<string> Lines, IssuedRecord? Record);

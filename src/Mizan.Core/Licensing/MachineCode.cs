using System.Security.Cryptography;
using System.Text;

namespace Mizan.Core.Licensing;

/// <summary>Something that identifies this computer. The Windows version reads the machine GUID; tests use a fixed text.</summary>
public interface IMachineId
{
    string RawId { get; }
}

/// <summary>
/// The short code the customer reads out or e-mails ("XXXXX-XXXXX"). The seller makes the key for exactly this code, so a key
/// does not work on another computer. It is a one-way hash: the code reveals nothing about the PC.
/// </summary>
public static class MachineCode
{
    public const int ByteLength = 6;

    public static string From(IMachineId machine) => From(machine.RawId);

    public static string From(string rawId)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes("AWB-machine|" + rawId.Trim().ToUpperInvariant()));
        return Format(hash.AsSpan(0, ByteLength));
    }

    public static string Format(ReadOnlySpan<byte> bytes) => Base32.Group(Base32.Encode(bytes), 5);

    /// <summary>The 6 bytes behind a code, or null when the text is not a machine code.</summary>
    public static byte[]? ToBytes(string? code)
    {
        if (Base32.Normalize(code).Length != (ByteLength * 8 + 4) / 5) return null;   // 10 characters
        byte[]? bytes = Base32.Decode(code);
        if (bytes == null || bytes.Length != ByteLength) return null;
        return bytes;
    }

    /// <summary>The code in its standard form (upper case, one dash) or null when it is not valid.</summary>
    public static string? Normalize(string? code)
    {
        byte[]? bytes = ToBytes(code);
        return bytes == null ? null : Format(bytes);
    }
}

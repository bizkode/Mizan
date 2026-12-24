using System.Security.Cryptography;

namespace Mizan.Core.Licensing;

/// <summary>What an activation key says.</summary>
public sealed record LicenseKeyData(LicensePlan Plan, string MachineCode, DateTime IssuedOn, DateTime? ExpiresOn, uint Serial)
{
    /// <summary>The last day this key works (lifetime keys never end).</summary>
    public DateTime End => ExpiresOn ?? DateTime.MaxValue;
}

/// <summary>
/// Activation keys are signed with the seller's PRIVATE key (kept only in the KeyGen tool) and checked here with the PUBLIC key
/// that ships inside the program. So the program can verify a key but cannot make one.
///
/// A key is 80 bytes: 16 bytes of facts + a 64-byte ECDSA P-256 signature over them, written in base32 groups.
///   byte 0      format version (1)
///   byte 1      plan (1 monthly, 2 annual, 3 lifetime)
///   bytes 2-7   machine code of the PC the key is for
///   bytes 8-9   day the key was issued (days since 1 Jan 2024)
///   bytes 10-11 last valid day (days since 1 Jan 2024; 0xFFFF = lifetime)
///   bytes 12-15 serial number (for the seller's own records)
/// The end date is inside the signed facts, so it cannot be moved by editing files on the PC.
/// </summary>
public sealed class LicenseKeyCodec
{
    public const int PayloadLength = 16, SignatureLength = 64;
    static readonly DateTime Epoch = new(2024, 1, 1);
    const ushort Forever = 0xFFFF;

    readonly byte[] publicKey;

    /// <param name="publicKeySpki">The seller's public key (X.509 SubjectPublicKeyInfo).</param>
    public LicenseKeyCodec(byte[] publicKeySpki) { publicKey = publicKeySpki; }

    /// <summary>Makes a key. Used by the KeyGen tool and by the tests - never by the shipped program.</summary>
    public static string Issue(byte[] privateKeyPkcs8, LicenseKeyData data)
    {
        byte[]? machine = MachineCode.ToBytes(data.MachineCode);
        if (machine == null) throw new ArgumentException("The machine code is not valid.");

        var payload = new byte[PayloadLength];
        payload[0] = 1;
        payload[1] = (byte)data.Plan;
        machine.CopyTo(payload, 2);
        WriteUInt16(payload, 8, DayNumber(data.IssuedOn));
        WriteUInt16(payload, 10, data.ExpiresOn.HasValue ? DayNumber(data.ExpiresOn.Value) : Forever);
        WriteUInt32(payload, 12, data.Serial);

        using var ecdsa = ECDsa.Create();
        ecdsa.ImportPkcs8PrivateKey(privateKeyPkcs8, out _);
        byte[] signature = ecdsa.SignData(payload, HashAlgorithmName.SHA256);

        var all = new byte[PayloadLength + SignatureLength];
        payload.CopyTo(all, 0);
        signature.CopyTo(all, PayloadLength);
        return Base32.Group(Base32.Encode(all), 8);
    }

    /// <summary>The facts in the key, or null when the text is damaged, not a key, or not signed by the seller.</summary>
    public LicenseKeyData? TryRead(string? text)
    {
        // exactly 128 characters: a key with something extra or missing is damaged
        if (Base32.Normalize(text).Length != (PayloadLength + SignatureLength) * 8 / 5) return null;
        byte[]? all = Base32.Decode(text);
        if (all == null || all.Length != PayloadLength + SignatureLength) return null;
        if (all[0] != 1 || all[1] is < 1 or > 3) return null;

        try
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(publicKey, out _);
            if (!ecdsa.VerifyData(all.AsSpan(0, PayloadLength), all.AsSpan(PayloadLength, SignatureLength), HashAlgorithmName.SHA256)) return null;
        }
        catch (CryptographicException) { return null; }

        ushort expiry = ReadUInt16(all, 10);
        return new LicenseKeyData(
            (LicensePlan)all[1],
            MachineCode.Format(all.AsSpan(2, MachineCode.ByteLength)),
            Epoch.AddDays(ReadUInt16(all, 8)),
            expiry == Forever ? null : Epoch.AddDays(expiry),
            ReadUInt32(all, 12));
    }

    static ushort DayNumber(DateTime date)
    {
        int days = (int)(date.Date - Epoch).TotalDays;
        if (days < 0 || days >= Forever) throw new ArgumentOutOfRangeException(nameof(date), "The date is outside the range a key can hold (2024 to 2223).");
        return (ushort)days;
    }

    static void WriteUInt16(byte[] b, int at, ushort v) { b[at] = (byte)(v >> 8); b[at + 1] = (byte)v; }
    static ushort ReadUInt16(byte[] b, int at) => (ushort)((b[at] << 8) | b[at + 1]);
    static void WriteUInt32(byte[] b, int at, uint v) { for (int i = 0; i < 4; i++) b[at + i] = (byte)(v >> (24 - 8 * i)); }
    static uint ReadUInt32(byte[] b, int at) => ((uint)b[at] << 24) | ((uint)b[at + 1] << 16) | ((uint)b[at + 2] << 8) | b[at + 3];
}

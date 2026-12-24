using System.Text;

namespace Mizan.Core.Licensing;

/// <summary>
/// Crockford base32: digits and capital letters without I, L, O, U, so a key read over the phone or typed from paper is hard to
/// get wrong. Decoding forgives case, dashes, spaces and the look-alikes (O = 0, I = L = 1).
/// </summary>
public static class Base32
{
    const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string Encode(ReadOnlySpan<byte> data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0, bits = 0;
        foreach (byte b in data)
        {
            buffer = (buffer << 8) | b;
            bits += 8;
            while (bits >= 5)
            {
                sb.Append(Alphabet[(buffer >> (bits - 5)) & 31]);
                bits -= 5;
            }
            buffer &= (1 << bits) - 1;
        }
        if (bits > 0) sb.Append(Alphabet[(buffer << (5 - bits)) & 31]);
        return sb.ToString();
    }

    /// <summary>The bytes, or null when the text has a character that is not part of the alphabet.</summary>
    public static byte[]? Decode(string? text)
    {
        string clean = Normalize(text);
        if (clean.Length == 0) return null;
        var bytes = new List<byte>(clean.Length * 5 / 8);
        int buffer = 0, bits = 0;
        foreach (char ch in clean)
        {
            int v = Alphabet.IndexOf(ch);
            if (v < 0) return null;
            buffer = (buffer << 5) | v;
            bits += 5;
            if (bits >= 8)
            {
                bytes.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
                buffer &= (1 << bits) - 1;
            }
        }
        return bytes.ToArray();
    }

    /// <summary>Upper case, no separators, look-alike letters replaced.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (char raw in text)
        {
            if (char.IsWhiteSpace(raw) || raw == '-' || raw == '_') continue;
            char ch = char.ToUpperInvariant(raw);
            sb.Append(ch switch { 'O' => '0', 'I' => '1', 'L' => '1', _ => ch });
        }
        return sb.ToString();
    }

    /// <summary>Groups of <paramref name="size"/> characters separated by dashes (easier to read and to copy).</summary>
    public static string Group(string text, int size)
    {
        var sb = new StringBuilder(text.Length + text.Length / size);
        for (int i = 0; i < text.Length; i += size)
        {
            if (i > 0) sb.Append('-');
            sb.Append(text, i, Math.Min(size, text.Length - i));
        }
        return sb.ToString();
    }
}

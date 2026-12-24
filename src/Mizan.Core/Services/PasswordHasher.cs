using System.Security.Cryptography;

namespace Mizan.Core.Services;

/// <summary>
/// PBKDF2-SHA256 password hashing. Stored form: "pbkdf2-sha256$iterations$saltBase64$hashBase64".
/// Passwords are never stored or logged in clear text.
/// </summary>
public static class PasswordHasher
{
    const string Prefix = "pbkdf2-sha256";
    const int SaltBytes = 16;
    const int HashBytes = 32;
    public const int DefaultIterations = 120_000;

    public static string Hash(string password, int iterations = DefaultIterations)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashBytes);
        return Prefix + "$" + iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
    }

    public static bool Verify(string password, string stored)
    {
        if (string.IsNullOrEmpty(stored)) return false;
        string[] parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix) return false;
        if (!int.TryParse(parts[1], out int iterations) || iterations < 1000) return false;
        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expected = Convert.FromBase64String(parts[3]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }
}

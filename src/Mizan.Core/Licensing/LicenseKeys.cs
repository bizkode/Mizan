namespace Mizan.Core.Licensing;

/// <summary>
/// The seller's PUBLIC key: lets the program check an activation key, but not make one.
/// Replace it with your own (keygen genpair) before you sell the program - see docs/LICENSING.md.
/// </summary>
public static class LicenseKeys
{
    public static readonly byte[] PublicKey = Convert.FromBase64String("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE3S8DaXMZA+62OgAzm4zSvU5tfHHeE8E73mc4mwEdFQS415akiE6/2FDGKfp2XebcWYRfu7c7PDarFv8ne8FZsA==");
}

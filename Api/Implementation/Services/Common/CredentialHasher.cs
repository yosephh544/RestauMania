using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using RestaurantManagement.Infrustructure.Common.Exceptions;

namespace RestaurantManagement.Implementation.Services.Common;

/// <summary>
/// One place for hashing passwords, PINs and one-time reset codes.
/// <para>
/// New hashes use <b>Argon2id</b> (the OWASP first choice) with OWASP's recommended minimum
/// parameters: 19 MiB memory, 2 iterations, 1 lane, 16-byte random salt, 32-byte output. They
/// are stored as standard PHC strings (<c>$argon2id$v=19$m=19456,t=2,p=1$salt$hash</c>) so the
/// parameters can be raised later without breaking existing hashes.
/// </para>
/// <para>
/// Existing bcrypt hashes (<c>$2a$/$2b$/$2y$</c>) still verify, and <see cref="NeedsRehash"/>
/// tells callers to replace them with Argon2id the next time the user signs in successfully,
/// so accounts move over without a migration or a forced reset.
/// </para>
/// </summary>
public static class CredentialHasher
{
    private const int MemoryKib = 19 * 1024;
    private const int Iterations = 2;
    private const int Parallelism = 1;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const string Prefix = "$argon2id$";

    /// <summary>Upper bound on input accepted for hashing, to keep hashing cost bounded.</summary>
    public const int MaxSecretBytes = 256;

    /// <summary>A real hash of a throwaway value: verifying against it costs the same as a real check.</summary>
    private static readonly Lazy<string> DummyHash = new(() => Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(16))));

    public static string Hash(string secret)
    {
        var bytes = SecretBytes(secret);
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        try
        {
            var hash = Derive(bytes, salt, MemoryKib, Iterations, Parallelism, HashBytes);
            return $"{Prefix}v=19$m={MemoryKib},t={Iterations},p={Parallelism}${B64(salt)}${B64(hash)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Constant-time check of a secret against an Argon2id or legacy bcrypt hash.</summary>
    public static bool Verify(string secret, string? storedHash)
    {
        if (string.IsNullOrEmpty(storedHash) || secret is null)
            return false;

        if (storedHash.StartsWith(Prefix, StringComparison.Ordinal))
            return VerifyArgon2(secret, storedHash);

        if (IsBcrypt(storedHash))
        {
            try
            {
                return BCrypt.Net.BCrypt.Verify(secret, storedHash);
            }
            catch (BCrypt.Net.SaltParseException)
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>Spends the same time as a real check; used when the account does not exist.</summary>
    public static void VerifyDummy(string secret) => Verify(secret ?? string.Empty, DummyHash.Value);

    /// <summary>True when the hash is bcrypt or uses weaker Argon2 parameters than today's.</summary>
    public static bool NeedsRehash(string? storedHash)
    {
        if (string.IsNullOrEmpty(storedHash) || !storedHash.StartsWith(Prefix, StringComparison.Ordinal))
            return true;
        return !TryParse(storedHash, out var m, out var t, out var p, out _, out var hash)
            || m < MemoryKib || t < Iterations || p != Parallelism || hash.Length < HashBytes;
    }

    private static bool VerifyArgon2(string secret, string storedHash)
    {
        if (!TryParse(storedHash, out var m, out var t, out var p, out var salt, out var expected))
            return false;
        // Refuse absurd parameters from a tampered row rather than burn memory on them.
        if (m is < 8 or > 1024 * 1024 || t is < 1 or > 16 || p is < 1 or > 16 || expected.Length is < 16 or > 64)
            return false;

        var bytes = SecretBytes(secret, throwWhenTooLong: false);
        if (bytes.Length == 0 && secret.Length > 0)
            return false;
        try
        {
            var actual = Derive(bytes, salt, m, t, p, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static byte[] Derive(byte[] secret, byte[] salt, int memoryKib, int iterations, int parallelism, int length)
    {
        using var argon = new Argon2id(secret)
        {
            Salt = salt,
            MemorySize = memoryKib,
            Iterations = iterations,
            DegreeOfParallelism = parallelism
        };
        return argon.GetBytes(length);
    }

    private static bool TryParse(string phc, out int m, out int t, out int p, out byte[] salt, out byte[] hash)
    {
        m = t = p = 0;
        salt = hash = Array.Empty<byte>();
        // $argon2id$v=19$m=19456,t=2,p=1$<salt>$<hash>
        var parts = phc.Split('$');
        if (parts.Length != 6 || parts[1] != "argon2id" || parts[2] != "v=19")
            return false;

        foreach (var pair in parts[3].Split(','))
        {
            var kv = pair.Split('=');
            if (kv.Length != 2 || !int.TryParse(kv[1], out var value))
                return false;
            switch (kv[0])
            {
                case "m": m = value; break;
                case "t": t = value; break;
                case "p": p = value; break;
                default: return false;
            }
        }

        try
        {
            salt = FromB64(parts[4]);
            hash = FromB64(parts[5]);
        }
        catch (FormatException)
        {
            return false;
        }

        return m > 0 && t > 0 && p > 0 && salt.Length >= 8 && hash.Length > 0;
    }

    private static bool IsBcrypt(string hash) =>
        hash.Length == 60 && (hash.StartsWith("$2a$") || hash.StartsWith("$2b$") || hash.StartsWith("$2y$"));

    private static byte[] SecretBytes(string secret, bool throwWhenTooLong = true)
    {
        var bytes = Encoding.UTF8.GetBytes(secret ?? string.Empty);
        if (bytes.Length <= MaxSecretBytes)
            return bytes;

        CryptographicOperations.ZeroMemory(bytes);
        if (throwWhenTooLong)
            throw new ValidationException("Password", "Password is too long.");
        return Array.Empty<byte>();
    }

    // PHC strings use standard base64 without padding.
    private static string B64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=');

    private static byte[] FromB64(string value) =>
        Convert.FromBase64String(value.PadRight(value.Length + (4 - value.Length % 4) % 4, '='));
}

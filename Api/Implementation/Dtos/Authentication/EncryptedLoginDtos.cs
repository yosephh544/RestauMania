using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Implementation.Dtos.Authentication;

/// <summary>
/// Server key and one-time challenge for an encrypted sign-in
/// (ECDH P-256 key agreement, HKDF-SHA256, AES-256-GCM).
/// </summary>
public class LoginKeyResponse
{
    public string Algorithm { get; init; } = EncryptedLoginFormat.Algorithm;

    /// <summary>Identifies the server key pair; it rotates periodically.</summary>
    public string KeyId { get; init; } = default!;

    /// <summary>Server public key: uncompressed P-256 point (0x04 || X || Y), base64.</summary>
    public string PublicKey { get; init; } = default!;

    /// <summary>Single-use random challenge, base64. Used as the HKDF salt and bound into the AAD.</summary>
    public string Challenge { get; init; } = default!;

    public DateTime ExpiresAt { get; init; }
}

/// <summary>Sign-in credentials encrypted to the server key returned by GET /auth/login-key.</summary>
public class EncryptedLoginRequest
{
    /// <summary>"password" or "pin".</summary>
    [Required, MaxLength(16)]
    public string Kind { get; set; } = default!;

    [Required, MaxLength(64)]
    public string KeyId { get; set; } = default!;

    [Required, MaxLength(128)]
    public string Challenge { get; set; } = default!;

    /// <summary>The client's one-off P-256 public key, uncompressed, base64.</summary>
    [Required, MaxLength(128)]
    public string ClientPublicKey { get; set; } = default!;

    /// <summary>12-byte AES-GCM nonce, base64.</summary>
    [Required, MaxLength(32)]
    public string Iv { get; set; } = default!;

    /// <summary>AES-GCM ciphertext followed by its 16-byte tag, base64. The plaintext is the
    /// JSON body the plain /login or /pin-login endpoint would take.</summary>
    [Required, MaxLength(4096)]
    public string Ciphertext { get; set; } = default!;
}

public static class EncryptedLoginFormat
{
    public const string Algorithm = "ECDH-P256+HKDF-SHA256+A256GCM";
    public const string Version = "rms-login-v1";
    public const string PasswordKind = "password";
    public const string PinKind = "pin";

    /// <summary>Additional authenticated data: ties the ciphertext to its kind, key and challenge.</summary>
    public static string Aad(string kind, string keyId, string challenge) => $"{Version}|{kind}|{keyId}|{challenge}";
}

using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using RestaurantManagement.Implementation.Dtos.Authentication;
using RestaurantManagement.Implementation.Interfaces.Authentication;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using ValidationException = RestaurantManagement.Infrustructure.Common.Exceptions.ValidationException;

namespace RestaurantManagement.Implementation.Services.Authentication;

/// <summary>
/// Encrypted sign-in. The client fetches the server's P-256 public key plus a one-time
/// challenge, agrees a shared secret with its own throwaway key (ECDH), derives an
/// AES-256-GCM key with HKDF (salt = challenge) and encrypts the credentials.
/// <list type="bullet">
/// <item>The password never crosses the network readable, and no reusable hash of it does either:
/// the server still receives and bcrypt-checks the real password.</item>
/// <item>Each challenge is accepted once and expires after two minutes, so a captured request
/// cannot be replayed.</item>
/// <item>Server key pairs live only in memory and rotate every few hours; the private key is
/// never stored or sent.</item>
/// </list>
/// This protects against someone passively recording traffic. It cannot stop an attacker who can
/// modify traffic on plain HTTP (they could serve altered JavaScript); only HTTPS does that.
/// Registered as a singleton.
/// </summary>
public sealed class LoginEnvelopeService : ILoginEnvelopeService, IDisposable
{
    private static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan KeyLifetime = TimeSpan.FromHours(6);
    private const int MaxOutstandingChallenges = 20_000;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly IConfiguration _configuration;
    private readonly object _keyLock = new();
    private readonly ConcurrentDictionary<string, Challenge> _challenges = new(StringComparer.Ordinal);
    private ServerKey _current;
    private ServerKey? _previous;

    private sealed record Challenge(string KeyId, DateTime ExpiresAt);

    private sealed class ServerKey(string id, ECDiffieHellman key, string publicKey, DateTime createdAt)
    {
        public string Id { get; } = id;
        public ECDiffieHellman Key { get; } = key;
        public string PublicKey { get; } = publicKey;
        public DateTime CreatedAt { get; } = createdAt;
    }

    public LoginEnvelopeService(IConfiguration configuration)
    {
        _configuration = configuration;
        _current = CreateKey();
    }

    public LoginKeyResponse IssueChallenge()
    {
        var key = CurrentKey();
        var now = DateTime.UtcNow;

        if (_challenges.Count >= MaxOutstandingChallenges)
        {
            PurgeExpired(now);
            if (_challenges.Count >= MaxOutstandingChallenges)
                throw new ServiceUnavailableException("Sign-in", "Too many sign-ins are in progress. Try again in a moment.");
        }

        var challenge = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var expiresAt = now + ChallengeLifetime;
        _challenges[challenge] = new Challenge(key.Id, expiresAt);

        return new LoginKeyResponse
        {
            KeyId = key.Id,
            PublicKey = key.PublicKey,
            Challenge = challenge,
            ExpiresAt = expiresAt
        };
    }

    public object Open(EncryptedLoginRequest request)
    {
        var kind = request.Kind?.Trim().ToLowerInvariant();
        if (kind is not (EncryptedLoginFormat.PasswordKind or EncryptedLoginFormat.PinKind))
            throw new BadRequestException("Unsupported sign-in kind.");

        // Consume the challenge first: whatever happens next, it can never be used again.
        if (!_challenges.TryRemove(request.Challenge, out var challenge)
            || challenge.ExpiresAt < DateTime.UtcNow
            || !string.Equals(challenge.KeyId, request.KeyId, StringComparison.Ordinal))
            throw new LoginKeyExpiredException();

        var serverKey = FindKey(request.KeyId) ?? throw new LoginKeyExpiredException();

        var salt = Decode(request.Challenge, 32);
        var clientPublic = Decode(request.ClientPublicKey, 65);
        var iv = Decode(request.Iv, 12);
        var sealedBytes = Decode(request.Ciphertext, null);
        if (clientPublic[0] != 0x04 || sealedBytes.Length <= 16)
            throw new BadRequestException("Invalid encrypted sign-in request.");

        byte[] shared;
        try
        {
            using var client = ECDiffieHellman.Create(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint { X = clientPublic[1..33], Y = clientPublic[33..65] }
            });
            lock (_keyLock)
                shared = serverKey.Key.DeriveRawSecretAgreement(client.PublicKey);
        }
        catch (CryptographicException)
        {
            throw new BadRequestException("Invalid encrypted sign-in request.");
        }

        var aesKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, salt,
            Encoding.UTF8.GetBytes(EncryptedLoginFormat.Version));
        CryptographicOperations.ZeroMemory(shared);

        var ciphertext = sealedBytes.AsSpan(0, sealedBytes.Length - 16);
        var tag = sealedBytes.AsSpan(sealedBytes.Length - 16);
        var plaintext = new byte[ciphertext.Length];
        var aad = Encoding.UTF8.GetBytes(EncryptedLoginFormat.Aad(kind, request.KeyId, request.Challenge));

        try
        {
            using var aes = new AesGcm(aesKey, 16);
            aes.Decrypt(iv, ciphertext, tag, plaintext, aad);
        }
        catch (CryptographicException)
        {
            throw new BadRequestException("Invalid encrypted sign-in request.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(aesKey);
        }

        try
        {
            object? credentials = kind == EncryptedLoginFormat.PasswordKind
                ? JsonSerializer.Deserialize<LoginRequest>(plaintext, JsonOptions)
                : JsonSerializer.Deserialize<PinLoginRequest>(plaintext, JsonOptions);
            if (credentials is null)
                throw new BadRequestException("Invalid encrypted sign-in request.");

            Validate(credentials);
            return credentials;
        }
        catch (JsonException)
        {
            throw new BadRequestException("Invalid encrypted sign-in request.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public void EnsurePlaintextLoginAllowed()
    {
        if (_configuration.GetValue<bool>("Security:RequireEncryptedLogin"))
            throw new EncryptedLoginRequiredException();
    }

    public void Dispose()
    {
        lock (_keyLock)
        {
            _current.Key.Dispose();
            _previous?.Key.Dispose();
        }
    }

    private static void Validate(object credentials)
    {
        var results = new List<ValidationResult>();
        if (Validator.TryValidateObject(credentials, new ValidationContext(credentials), results, validateAllProperties: true))
            return;

        var first = results[0];
        throw new ValidationException(first.MemberNames.FirstOrDefault() ?? "Credentials",
            first.ErrorMessage ?? "Invalid sign-in details.");
    }

    private ServerKey CurrentKey()
    {
        lock (_keyLock)
        {
            if (DateTime.UtcNow - _current.CreatedAt < KeyLifetime)
                return _current;

            // Keep the previous key so challenges issued just before the switch still open.
            _previous?.Key.Dispose();
            _previous = _current;
            _current = CreateKey();
            return _current;
        }
    }

    private ServerKey? FindKey(string keyId)
    {
        lock (_keyLock)
        {
            if (_current.Id == keyId) return _current;
            if (_previous?.Id == keyId) return _previous;
            return null;
        }
    }

    private void PurgeExpired(DateTime now)
    {
        foreach (var entry in _challenges)
            if (entry.Value.ExpiresAt < now)
                _challenges.TryRemove(entry.Key, out _);
    }

    private static ServerKey CreateKey()
    {
        var key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q = key.ExportParameters(includePrivateParameters: false).Q;
        var publicKey = new byte[65];
        publicKey[0] = 0x04;
        q.X!.CopyTo(publicKey, 1);
        q.Y!.CopyTo(publicKey, 33);
        return new ServerKey(
            Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant(),
            key,
            Convert.ToBase64String(publicKey),
            DateTime.UtcNow);
    }

    private static byte[] Decode(string value, int? expectedLength)
    {
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(value);
        }
        catch (FormatException)
        {
            throw new BadRequestException("Invalid encrypted sign-in request.");
        }

        if (expectedLength is { } length && bytes.Length != length)
            throw new BadRequestException("Invalid encrypted sign-in request.");
        return bytes;
    }
}

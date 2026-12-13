using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using RestaurantManagement.Implementation.Dtos.Authentication;
using RestaurantManagement.Implementation.Services.Authentication;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class LoginEnvelopeTests
{
    private static LoginEnvelopeService NewService(bool requireEncrypted = false) => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Security:RequireEncryptedLogin"] = requireEncrypted.ToString()
        }).Build());

    /// <summary>Same steps as the browser's login-crypto.ts, written with .NET primitives.</summary>
    private static EncryptedLoginRequest Seal(LoginKeyResponse key, string kind, object credentials)
    {
        var serverPublic = Convert.FromBase64String(key.PublicKey);
        using var server = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = serverPublic[1..33], Y = serverPublic[33..65] }
        });
        using var client = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var q = client.ExportParameters(false).Q;
        var clientPublic = new byte[65];
        clientPublic[0] = 4;
        q.X!.CopyTo(clientPublic, 1);
        q.Y!.CopyTo(clientPublic, 33);

        var shared = client.DeriveRawSecretAgreement(server.PublicKey);
        var aesKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32,
            Convert.FromBase64String(key.Challenge), Encoding.UTF8.GetBytes(EncryptedLoginFormat.Version));
        var iv = RandomNumberGenerator.GetBytes(12);
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(credentials);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(aesKey, 16))
            aes.Encrypt(iv, plaintext, ciphertext, tag,
                Encoding.UTF8.GetBytes(EncryptedLoginFormat.Aad(kind, key.KeyId, key.Challenge)));

        return new EncryptedLoginRequest
        {
            Kind = kind,
            KeyId = key.KeyId,
            Challenge = key.Challenge,
            ClientPublicKey = Convert.ToBase64String(clientPublic),
            Iv = Convert.ToBase64String(iv),
            Ciphertext = Convert.ToBase64String(ciphertext.Concat(tag).ToArray())
        };
    }

    [Fact]
    public void Password_envelope_opens_to_the_original_credentials()
    {
        using var service = NewService();
        var request = Seal(service.IssueChallenge(), "password", new { username = "waiter1", password = "S3cret pass!" });

        var credentials = Assert.IsType<LoginRequest>(service.Open(request));
        Assert.Equal("waiter1", credentials.Username);
        Assert.Equal("S3cret pass!", credentials.Password);
    }

    [Fact]
    public void Pin_envelope_is_validated_like_the_plain_endpoint()
    {
        using var service = NewService();
        var ok = Seal(service.IssueChallenge(), "pin", new { username = "cook", pin = "1234" });
        Assert.IsType<PinLoginRequest>(service.Open(ok));

        var bad = Seal(service.IssueChallenge(), "pin", new { username = "cook", pin = "12" });
        Assert.Throws<ValidationException>(() => service.Open(bad));
    }

    [Fact]
    public void A_captured_request_cannot_be_replayed()
    {
        using var service = NewService();
        var request = Seal(service.IssueChallenge(), "password", new { username = "a", password = "password1" });
        service.Open(request);

        Assert.Throws<LoginKeyExpiredException>(() => service.Open(request));
    }

    [Fact]
    public void Changing_the_kind_or_ciphertext_breaks_the_envelope()
    {
        using var service = NewService();
        var swapped = Seal(service.IssueChallenge(), "password", new { username = "a", password = "password1" });
        swapped.Kind = "pin";
        Assert.Throws<BadRequestException>(() => service.Open(swapped));

        var flipped = Seal(service.IssueChallenge(), "password", new { username = "a", password = "password1" });
        var bytes = Convert.FromBase64String(flipped.Ciphertext);
        bytes[0] ^= 1;
        flipped.Ciphertext = Convert.ToBase64String(bytes);
        Assert.Throws<BadRequestException>(() => service.Open(flipped));
    }

    [Fact]
    public void Unknown_challenge_is_refused()
    {
        using var service = NewService();
        var request = Seal(service.IssueChallenge(), "password", new { username = "a", password = "password1" });
        request.Challenge = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        Assert.Throws<LoginKeyExpiredException>(() => service.Open(request));
    }

    [Fact]
    public void Plaintext_login_can_be_switched_off()
    {
        using var allowed = NewService();
        allowed.EnsurePlaintextLoginAllowed();

        using var required = NewService(requireEncrypted: true);
        Assert.Throws<EncryptedLoginRequiredException>(() => required.EnsurePlaintextLoginAllowed());
    }
}

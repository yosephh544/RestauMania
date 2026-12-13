using RestaurantManagement.Implementation.Services.Common;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class CredentialHasherTests
{
    [Fact]
    public void New_hashes_are_argon2id_with_owasp_parameters_and_a_random_salt()
    {
        var first = CredentialHasher.Hash("correct horse battery");
        var second = CredentialHasher.Hash("correct horse battery");

        Assert.StartsWith("$argon2id$v=19$m=19456,t=2,p=1$", first);
        Assert.NotEqual(first, second);
        Assert.True(CredentialHasher.Verify("correct horse battery", first));
        Assert.False(CredentialHasher.Verify("correct horse batterz", first));
        Assert.False(CredentialHasher.NeedsRehash(first));
        Assert.True(first.Length <= 255);
    }

    [Fact]
    public void Existing_bcrypt_hashes_still_verify_and_are_flagged_for_upgrade()
    {
        var legacy = BCrypt.Net.BCrypt.HashPassword("1234", 4);

        Assert.True(CredentialHasher.Verify("1234", legacy));
        Assert.False(CredentialHasher.Verify("1235", legacy));
        Assert.True(CredentialHasher.NeedsRehash(legacy));
    }

    [Fact]
    public void Weaker_argon2_parameters_are_flagged_for_upgrade()
    {
        var current = CredentialHasher.Hash("pin");
        var weaker = current.Replace("m=19456,t=2", "m=4096,t=1");
        Assert.True(CredentialHasher.NeedsRehash(weaker));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("plaintext")]
    [InlineData("$argon2id$v=19$m=999999999,t=2,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    public void Missing_or_malformed_hashes_never_verify(string? stored)
    {
        Assert.False(CredentialHasher.Verify("anything", stored));
    }

    [Fact]
    public void Tampering_with_the_stored_hash_breaks_verification()
    {
        var hash = CredentialHasher.Hash("secret-password");
        var last = hash[^1] == 'A' ? 'B' : 'A';
        Assert.False(CredentialHasher.Verify("secret-password", hash[..^1] + last));
    }
}

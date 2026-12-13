using RestaurantManagement.Implementation.Dtos.Authentication;

namespace RestaurantManagement.Implementation.Interfaces.Authentication;

/// <summary>Issues sign-in keys and opens encrypted sign-in requests.</summary>
public interface ILoginEnvelopeService
{
    LoginKeyResponse IssueChallenge();

    /// <summary>Decrypts and validates the request; each challenge works only once.</summary>
    object Open(EncryptedLoginRequest request);

    /// <summary>Throws when plaintext sign-in is switched off (Security:RequireEncryptedLogin).</summary>
    void EnsurePlaintextLoginAllowed();
}

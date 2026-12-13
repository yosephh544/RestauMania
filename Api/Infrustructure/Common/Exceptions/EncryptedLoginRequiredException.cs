using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Infrustructure.Common.Exceptions;

/// <summary>Plaintext sign-in is switched off (Security:RequireEncryptedLogin). Maps to HTTP 400.</summary>
public class EncryptedLoginRequiredException : AppException
{
    public EncryptedLoginRequiredException()
        : base("This app version must be updated to sign in.", 400, ErrorCodes.EncryptedLoginRequired) { }
}

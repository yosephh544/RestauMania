using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Infrustructure.Common.Exceptions;

/// <summary>
/// The encrypted sign-in used a server key or one-time challenge that is unknown, already
/// used or expired. Clients fetch a fresh key and retry once. Maps to HTTP 400.
/// </summary>
public class LoginKeyExpiredException : AppException
{
    public LoginKeyExpiredException()
        : base("The sign-in session expired. Please try again.", 400, ErrorCodes.LoginKeyExpired) { }
}

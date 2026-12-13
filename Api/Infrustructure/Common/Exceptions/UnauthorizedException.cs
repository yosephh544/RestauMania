using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Infrustructure.Common.Exceptions;

/// <summary>
/// Thrown when a request lacks valid authentication credentials. Maps to HTTP 401.
/// </summary>
public class UnauthorizedException : AppException
{
    public UnauthorizedException(string message = ErrorMessages.Unauthorized)
        : base(message, 401, ErrorCodes.Unauthorized) { }
}

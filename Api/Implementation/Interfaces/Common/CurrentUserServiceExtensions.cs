using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;

namespace RestaurantManagement.Implementation.Interfaces.Common;

public static class CurrentUserServiceExtensions
{
    /// <summary>The signed-in user's id; throws 401 when the access token carries none.</summary>
    public static Guid RequireUserId(this ICurrentUserService currentUser) =>
        currentUser.UserId ?? throw new UnauthorizedException(ErrorMessages.IdentityNotVerified);
}

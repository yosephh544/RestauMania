using RestaurantManagement.Infrustructure.Models.Identity;

namespace RestaurantManagement.Implementation.Interfaces.Common;

public interface IJwtTokenService
{
    /// <param name="sessionId">Id of the refresh token issued alongside; lets the API reject the
    /// access token as soon as that session is logged out or revoked.</param>
    string GenerateAccessToken(User user, Guid? activeBranchId = null, Guid? sessionId = null);
    string GenerateRefreshToken();
    string HashToken(string token);
}

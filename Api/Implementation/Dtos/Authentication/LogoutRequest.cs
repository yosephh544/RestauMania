using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Implementation.Dtos.Authentication;

public class LogoutRequest
{
    /// <summary>
    /// Refresh token to revoke. Optional: the session behind the caller's access token is
    /// always ended, so a client that lost its refresh token can still log out.
    /// </summary>
    [MaxLength(512)]
    public string? RefreshToken { get; set; }

    public string? DeviceToken { get; set; }
}

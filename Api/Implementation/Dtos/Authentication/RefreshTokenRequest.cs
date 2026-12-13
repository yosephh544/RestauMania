using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Implementation.Dtos.Authentication;

public class RefreshTokenRequest
{
    [Required(ErrorMessage = "Refresh token is required.")]
    [MaxLength(512)]
    public string RefreshToken { get; set; } = default!;
}

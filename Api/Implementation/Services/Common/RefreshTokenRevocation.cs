using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Identity;

namespace RestaurantManagement.Implementation.Services.Common;

/// <summary>Reasons stored on revoked refresh tokens (refresh_tokens.RevokedReason).</summary>
public static class RefreshTokenRevokeReasons
{
    public const string Rotated = "Rotated during token refresh";
    public const string LoggedOut = "User logged out";
    public const string ReuseDetected = "Refresh token reuse detected";
    public const string CredentialsChanged = "Account credentials changed";
    public const string UpdatedByAdministrator = "Account was updated by an administrator";
    public const string AccountDeactivated = "User account was deactivated";
    public const string PasswordReset = "Password reset";
}

public static class RefreshTokenRevocation
{
    public static void Revoke(this RefreshToken token, string reason, DateTime? at = null)
    {
        token.IsRevoked = true;
        token.RevokedAt = at ?? DateTime.UtcNow;
        token.RevokedReason = reason;
    }

    /// <summary>
    /// Marks every live refresh token of the user as revoked. The caller saves, so the
    /// revocation commits together with the change that caused it.
    /// </summary>
    public static async Task RevokeActiveRefreshTokensAsync(
        this RestaurantDbContext db,
        Guid userId,
        string reason,
        CancellationToken ct,
        DateTime? at = null)
    {
        var now = at ?? DateTime.UtcNow;
        var tokens = await db.RefreshTokens
            .Where(t => t.UserId == userId && !t.IsRevoked)
            .ToListAsync(ct);

        foreach (var token in tokens)
            token.Revoke(reason, now);
    }
}

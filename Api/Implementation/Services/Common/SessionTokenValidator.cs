using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Implementation.Services.Common;

/// <summary>
/// Server-side check run for every bearer token after its signature and lifetime are valid.
/// A JWT on its own stays usable until it expires; this ties it back to the refresh token
/// (sign-in session) it was issued with, so logout, password changes, password resets,
/// deactivation and refresh-token theft take effect on the very next request.
/// </summary>
public static class SessionTokenValidator
{
    /// <summary>Returns null when the token may be used, otherwise the reason it is refused.</summary>
    public static async Task<string?> ValidateAsync(
        RestaurantDbContext db,
        ClaimsPrincipal principal,
        DateTime issuedAtUtc,
        CancellationToken ct)
    {
        var userClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("userId")?.Value;
        if (!Guid.TryParse(userClaim, out var userId))
            return "Token has no user.";

        // Tokens issued before sessions were tracked carry no session id. Refusing them makes
        // clients refresh once, which issues a session-bound token.
        if (!Guid.TryParse(principal.FindFirst(SessionClaimNames.SessionId)?.Value, out var sessionId))
            return "Token is not bound to a session.";

        // JsonWebToken reports a missing "iat" as DateTime.MinValue.
        if (issuedAtUtc <= DateTime.UnixEpoch)
            return "Token has no issue time.";
        var issuedAt = DateTime.SpecifyKind(issuedAtUtc, DateTimeKind.Utc);

        var session = await db.RefreshTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.Id == sessionId)
            .Select(t => new { t.UserId, t.IsRevoked, t.RevokedReason, t.ExpiresAt, UserActive = t.User.IsActive })
            .FirstOrDefaultAsync(ct);

        if (session is null || session.UserId != userId)
            return "Session not found.";

        // The session hit its maximum length (Jwt:MaxSessionHours): end its access tokens too.
        if (session.ExpiresAt <= DateTime.UtcNow)
            return "Session expired.";

        if (!session.UserActive)
            return "Account is deactivated.";

        // A rotated session lives on in its successor; anything else (logout, reuse, resets) ends it.
        if (session.IsRevoked && session.RevokedReason != RefreshTokenRevokeReasons.Rotated)
            return "Session was revoked.";

        // Account-wide revocations (password change/reset, admin edits, deactivation, token
        // reuse) after this token was issued also end older tokens of rotated sessions.
        // The one-second margin covers the iat claim's whole-second precision.
        var revokedAfter = issuedAt.AddSeconds(1);
        var accountRevoked = await db.RefreshTokens
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(t => t.UserId == userId
                && t.IsRevoked
                && t.RevokedAt > revokedAfter
                && t.RevokedReason != RefreshTokenRevokeReasons.Rotated
                && t.RevokedReason != RefreshTokenRevokeReasons.LoggedOut, ct);

        return accountRevoked ? "Account sessions were revoked." : null;
    }
}

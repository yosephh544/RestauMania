using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Identity;
using RestaurantManagement.Infrustructure.Models.Identity;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class SessionSecurityTests
{
    private static RestaurantDbContext NewDb() => new(new DbContextOptionsBuilder<RestaurantDbContext>()
        .UseInMemoryDatabase("Sessions_" + Guid.NewGuid().ToString("N")).Options);

    private static async Task<(User User, RefreshToken Session)> SeedAsync(RestaurantDbContext db, bool active = true)
    {
        var user = new User
        {
            Id = Guid.NewGuid(), FullName = "Test Waiter", Username = "waiter",
            Role = UserRole.Waiter, IsActive = active
        };
        var session = new RefreshToken
        {
            Id = Guid.NewGuid(), UserId = user.Id, TokenHash = Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddDays(7), CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        db.RefreshTokens.Add(session);
        await db.SaveChangesAsync();
        return (user, session);
    }

    private static ClaimsPrincipal Principal(Guid userId, Guid? sessionId) => new(new ClaimsIdentity(
        new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) }
            .Concat(sessionId is { } s ? new[] { new Claim(SessionClaimNames.SessionId, s.ToString()) } : []),
        "Bearer"));

    private static readonly DateTime IssuedAt = DateTime.UtcNow.AddMinutes(-1);

    [Fact]
    public async Task Live_session_is_accepted()
    {
        await using var db = NewDb();
        var (user, session) = await SeedAsync(db);
        Assert.Null(await SessionTokenValidator.ValidateAsync(db, Principal(user.Id, session.Id), IssuedAt, default));
    }

    [Fact]
    public async Task Token_without_session_is_refused()
    {
        await using var db = NewDb();
        var (user, _) = await SeedAsync(db);
        Assert.NotNull(await SessionTokenValidator.ValidateAsync(db, Principal(user.Id, null), IssuedAt, default));
    }

    [Fact]
    public async Task Logged_out_session_is_refused()
    {
        await using var db = NewDb();
        var (user, session) = await SeedAsync(db);
        session.Revoke(RefreshTokenRevokeReasons.LoggedOut);
        await db.SaveChangesAsync();
        Assert.NotNull(await SessionTokenValidator.ValidateAsync(db, Principal(user.Id, session.Id), IssuedAt, default));
    }

    [Fact]
    public async Task Rotated_session_stays_valid_until_access_token_expires()
    {
        await using var db = NewDb();
        var (user, session) = await SeedAsync(db);
        session.Revoke(RefreshTokenRevokeReasons.Rotated);
        await db.SaveChangesAsync();
        Assert.Null(await SessionTokenValidator.ValidateAsync(db, Principal(user.Id, session.Id), IssuedAt, default));
    }

    [Fact]
    public async Task Password_change_after_issue_ends_older_rotated_tokens()
    {
        await using var db = NewDb();
        var (user, session) = await SeedAsync(db);
        session.Revoke(RefreshTokenRevokeReasons.Rotated);
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(), UserId = user.Id, TokenHash = "successor",
            ExpiresAt = DateTime.UtcNow.AddDays(7), CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        await db.RevokeActiveRefreshTokensAsync(user.Id, RefreshTokenRevokeReasons.CredentialsChanged, default);
        await db.SaveChangesAsync();

        Assert.NotNull(await SessionTokenValidator.ValidateAsync(db, Principal(user.Id, session.Id), IssuedAt, default));
    }

    [Fact]
    public async Task Session_past_its_maximum_length_is_refused()
    {
        await using var db = NewDb();
        var (user, session) = await SeedAsync(db);
        session.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        Assert.NotNull(await SessionTokenValidator.ValidateAsync(db, Principal(user.Id, session.Id), IssuedAt, default));
    }

    [Fact]
    public async Task Deactivated_account_is_refused()
    {
        await using var db = NewDb();
        var (user, session) = await SeedAsync(db, active: false);
        Assert.NotNull(await SessionTokenValidator.ValidateAsync(db, Principal(user.Id, session.Id), IssuedAt, default));
    }

    [Fact]
    public async Task Session_of_another_user_is_refused()
    {
        await using var db = NewDb();
        var (_, session) = await SeedAsync(db);
        Assert.NotNull(await SessionTokenValidator.ValidateAsync(db, Principal(Guid.NewGuid(), session.Id), IssuedAt, default));
    }

    [Fact]
    public void Access_token_carries_session_id_issue_time_and_unique_id()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = new string('k', 48),
            ["Jwt:ExpiryMinutes"] = "15"
        }).Build();
        var service = new JwtTokenService(config);
        var user = new User { Id = Guid.NewGuid(), FullName = "A", Username = "a", Role = UserRole.Waiter };
        var sessionId = Guid.NewGuid();

        var first = new JwtSecurityTokenHandler().ReadJwtToken(service.GenerateAccessToken(user, null, sessionId));
        var second = new JwtSecurityTokenHandler().ReadJwtToken(service.GenerateAccessToken(user, null, sessionId));

        Assert.Equal(sessionId.ToString(), first.Claims.Single(c => c.Type == SessionClaimNames.SessionId).Value);
        Assert.Contains(first.Claims, c => c.Type == JwtRegisteredClaimNames.Iat);
        Assert.NotEqual(first.Id, second.Id);
        Assert.InRange((first.ValidTo - DateTime.UtcNow).TotalMinutes, 14, 15.1);
    }
}

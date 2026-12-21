using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Api.Authorization;

/// <summary>
/// Checks permissions against the database on every request (never the token's claims), using
/// the restaurant's own role permissions when its Owner has customised them.
/// </summary>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly RestaurantDbContext _dbContext;
    private HashSet<string>? _cached;
    private Guid _cachedFor;

    public PermissionAuthorizationHandler(RestaurantDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? context.User.FindFirstValue("userId");

        if (!Guid.TryParse(userIdValue, out var userId))
            return;

        // The handler is scoped, so this caches one lookup per request.
        if (_cached is null || _cachedFor != userId)
        {
            _cached = await EffectivePermissions.ForUserAsync(_dbContext, userId);
            _cachedFor = userId;
        }

        if (_cached.Contains(requirement.Permission))
            context.Succeed(requirement);
    }
}

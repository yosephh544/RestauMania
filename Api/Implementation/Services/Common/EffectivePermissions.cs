using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Implementation.Services.Common;

/// <summary>
/// Resolves which permissions a user really holds: the restaurant's own set for the user's
/// role when the Owner has customised it, otherwise the platform defaults for that role.
/// Every permission decision (policies, tokens, profile, service checks) goes through here
/// so one restaurant's role edits never reach another restaurant's staff.
/// </summary>
public static class EffectivePermissions
{
    /// <summary>Permissions of an active user with an active role; empty otherwise.</summary>
    public static async Task<HashSet<string>> ForUserAsync(RestaurantDbContext db, Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive && u.RoleId != null && u.RoleEntity!.IsActive)
            .Select(u => new { u.RoleId, u.RestaurantId })
            .FirstOrDefaultAsync(ct);

        return user is null
            ? new HashSet<string>(StringComparer.Ordinal)
            : await ForRoleAsync(db, user.RoleId!.Value, user.RestaurantId, ct);
    }

    /// <summary>Permissions a role carries inside one restaurant (null = platform account).</summary>
    public static async Task<HashSet<string>> ForRoleAsync(RestaurantDbContext db, Guid roleId, Guid? restaurantId, CancellationToken ct = default)
    {
        if (restaurantId is { } restaurant)
        {
            var customId = await db.RestaurantRoles
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(r => r.RestaurantId == restaurant && r.RoleId == roleId)
                .Select(r => (Guid?)r.Id)
                .FirstOrDefaultAsync(ct);

            if (customId is { } id)
            {
                var custom = await db.RestaurantRolePermissions
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(p => p.RestaurantRoleId == id)
                    .Select(p => p.Permission.Name)
                    .ToListAsync(ct);
                return custom.ToHashSet(StringComparer.Ordinal);
            }
        }

        var defaults = await db.RolePermissions
            .AsNoTracking()
            .Where(rp => rp.RoleId == roleId)
            .Select(rp => rp.Permission.Name)
            .ToListAsync(ct);
        return defaults.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Synchronous variant for callers that cannot await (e.g. <c>ICurrentUserService.HasPermission</c>).</summary>
    public static HashSet<string> ForUser(RestaurantDbContext db, Guid userId) =>
        ForUserAsync(db, userId).GetAwaiter().GetResult();
}

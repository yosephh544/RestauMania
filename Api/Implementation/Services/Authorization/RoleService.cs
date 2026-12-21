using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Authorization;
using RestaurantManagement.Implementation.Interfaces.Authorization;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Identity;

namespace RestaurantManagement.Implementation.Services.Authorization;

/// <summary>
/// Role permission management. Roles are shared by every restaurant, so a restaurant's edits
/// are stored as that restaurant's own permission set (<see cref="RestaurantRole"/>) and never
/// touch other tenants. Only the SuperAdmin, without a restaurant selected, edits the platform
/// defaults that restaurants start from.
/// </summary>
public class RoleService : IRoleService
{
    private readonly RestaurantDbContext _dbContext;
    private readonly ITenantContext _tenant;
    private readonly ICurrentUserService _currentUser;

    public RoleService(RestaurantDbContext dbContext, ITenantContext tenant, ICurrentUserService currentUser)
    {
        _dbContext = dbContext;
        _tenant = tenant;
        _currentUser = currentUser;
    }

    private Guid? RestaurantId => _tenant.HasTenant ? _tenant.RestaurantId : null;

    public async Task<List<RoleResponse>> GetRolesAsync(CancellationToken ct = default)
    {
        var roles = await _dbContext.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .ToListAsync(ct);

        // Users are tenant-filtered, so these counts cover the selected restaurant only.
        var counts = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.RoleId != null)
            .GroupBy(u => u.RoleId!.Value)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count, ct);

        var result = new List<RoleResponse>(roles.Count);
        foreach (var role in roles)
        {
            // The platform SuperAdmin role is not something a restaurant manages.
            if (RestaurantId is not null && role.Name == Roles.SuperAdmin)
                continue;

            var permissions = await EffectivePermissions.ForRoleAsync(_dbContext, role.Id, RestaurantId, ct);
            result.Add(Map(role, permissions, counts.GetValueOrDefault(role.Id)));
        }

        return result;
    }

    public async Task<RoleResponse> UpdatePermissionsAsync(
        Guid roleId,
        UpdateRolePermissionsRequest request,
        CancellationToken ct = default)
    {
        var role = await _dbContext.Roles
            .FirstOrDefaultAsync(r => r.Id == roleId, ct)
            ?? throw new NotFoundException("Role", roleId);

        if (string.Equals(role.Name, Roles.Owner, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("The Owner role always has every permission and cannot be modified.");

        if (string.Equals(role.Name, Roles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("The SuperAdmin role always has every permission and cannot be modified.");

        var actorRole = _currentUser.Role;
        var actorIsSuperAdmin = string.Equals(actorRole, Roles.SuperAdmin, StringComparison.Ordinal);

        // Nobody edits their own role or one above it (a Manager given roles.manage cannot
        // widen the Manager role it holds).
        if (!RoleHierarchy.CanManage(actorRole, role.Name))
            throw new ForbiddenException("You can only change roles below your own.");

        // Without a restaurant selected the edit would change the platform defaults.
        if (RestaurantId is null && !actorIsSuperAdmin)
            throw new ForbiddenException("Select a restaurant before changing role permissions.");

        var requestedNames = request.Permissions
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Load permissions and match in memory: EF Core's OPENJSON translation of list Contains
        // is rejected by this SQL Server instance.
        var permissionIds = await _dbContext.Permissions
            .ToDictionaryAsync(p => p.Name, p => p.Id, StringComparer.OrdinalIgnoreCase, ct);

        var unknown = requestedNames.Where(name => !permissionIds.ContainsKey(name)).ToList();
        if (unknown.Count > 0)
            throw new ValidationException("Permissions", $"Unknown permissions: {string.Join(", ", unknown)}.");

        var reserved = requestedNames.Where(name => Permissions.SuperAdminOnly.Contains(name)).ToList();
        if (reserved.Count > 0)
            throw new ValidationException(
                "Permissions",
                $"Only the SuperAdmin can hold: {string.Join(", ", reserved)}.");

        // Nobody hands out a permission they do not hold themselves.
        if (!actorIsSuperAdmin && _currentUser.UserId is { } actorId)
        {
            var own = await EffectivePermissions.ForUserAsync(_dbContext, actorId, ct);
            var notHeld = requestedNames.Where(name => !own.Contains(name, StringComparer.OrdinalIgnoreCase)).ToList();
            if (notHeld.Count > 0)
                throw new ForbiddenException($"You cannot grant permissions you do not have: {string.Join(", ", notHeld)}.");
        }

        var desiredIds = requestedNames.Select(name => permissionIds[name]).ToHashSet();

        if (RestaurantId is { } restaurantId)
            await SaveRestaurantPermissionsAsync(role, restaurantId, desiredIds, ct);
        else
            await SaveDefaultPermissionsAsync(role, desiredIds, ct);

        await _dbContext.SaveChangesAsync(ct);

        var permissions = await EffectivePermissions.ForRoleAsync(_dbContext, role.Id, RestaurantId, ct);
        var userCount = await _dbContext.Users.CountAsync(u => u.RoleId == role.Id, ct);
        return Map(role, permissions, userCount);
    }

    private async Task SaveRestaurantPermissionsAsync(Role role, Guid restaurantId, HashSet<Guid> desiredIds, CancellationToken ct)
    {
        var custom = await _dbContext.RestaurantRoles
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.RestaurantId == restaurantId && r.RoleId == role.Id, ct);

        if (custom is null)
        {
            custom = new RestaurantRole
            {
                Id = Guid.NewGuid(),
                RestaurantId = restaurantId,
                RoleId = role.Id
            };
            _dbContext.RestaurantRoles.Add(custom);
        }

        custom.UpdatedAt = DateTime.UtcNow;
        custom.UpdatedByUserId = _currentUser.UserId;

        foreach (var stale in custom.Permissions.Where(p => !desiredIds.Contains(p.PermissionId)).ToList())
            _dbContext.RestaurantRolePermissions.Remove(stale);

        var existingIds = custom.Permissions.Select(p => p.PermissionId).ToHashSet();
        foreach (var permissionId in desiredIds.Where(id => !existingIds.Contains(id)))
        {
            _dbContext.RestaurantRolePermissions.Add(new RestaurantRolePermission
            {
                RestaurantRoleId = custom.Id,
                PermissionId = permissionId
            });
        }
    }

    private async Task SaveDefaultPermissionsAsync(Role role, HashSet<Guid> desiredIds, CancellationToken ct)
    {
        var existing = await _dbContext.RolePermissions
            .Where(rp => rp.RoleId == role.Id)
            .ToListAsync(ct);

        foreach (var stale in existing.Where(rp => !desiredIds.Contains(rp.PermissionId)))
            _dbContext.RolePermissions.Remove(stale);

        var existingIds = existing.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var permissionId in desiredIds.Where(id => !existingIds.Contains(id)))
        {
            _dbContext.RolePermissions.Add(new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permissionId
            });
        }
    }

    private static RoleResponse Map(Role role, IEnumerable<string> permissions, int userCount) => new()
    {
        Id = role.Id,
        Name = role.Name,
        Description = role.Description,
        IsActive = role.IsActive,
        Permissions = permissions.OrderBy(name => name, StringComparer.Ordinal).ToList(),
        UserCount = userCount
    };
}

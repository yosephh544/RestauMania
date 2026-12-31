using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Authorization;
using RestaurantManagement.Implementation.Interfaces.Authorization;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Enums.Identity;
using RestaurantManagement.Infrustructure.Common.Extensions;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Implementation.Services.Common;

namespace RestaurantManagement.Implementation.Services.Authorization;

public class UserService : IUserService
{
    private readonly RestaurantDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly ITenantContext _tenantContext;

    public UserService(
        RestaurantDbContext dbContext,
        ICurrentUserService currentUserService,
        ITenantContext tenantContext)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _tenantContext = tenantContext;
    }

    private string? ActorRole => _currentUserService.Role;

    // Password-based roles cannot use the floor PIN, so they need a password to sign in.
    private static bool UsesPassword(string roleName) =>
        string.Equals(roleName, Roles.SuperAdmin, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(roleName, Roles.Owner, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(roleName, Roles.Manager, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(roleName, Roles.Cashier, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(roleName, Roles.Storekeeper, StringComparison.OrdinalIgnoreCase);

    private static UserRole ParseLegacyRole(string roleName) =>
        Enum.TryParse<UserRole>(roleName, true, out var role) ? role : UserRole.Waiter;

    private static bool IsOwnerRole(string roleName) =>
        string.Equals(roleName, Roles.Owner, StringComparison.OrdinalIgnoreCase);

    private static bool IsManagerRole(string roleName) =>
        string.Equals(roleName, Roles.Manager, StringComparison.OrdinalIgnoreCase);

    // Owners work across every branch of the restaurant; managers can be assigned several.
    private static bool SupportsMultipleBranches(string roleName) =>
        IsOwnerRole(roleName) || IsManagerRole(roleName);

    public async Task<UserResponse> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        var username = request.Username.Trim().ToLowerInvariant();

        if (await _dbContext.Users.IgnoreQueryFilters().AnyAsync(u => u.Username == username, ct))
            throw new ConflictException("User", "Username", username);

        var roleName = request.Role.Trim();

        if (!RoleHierarchy.CanAssign(ActorRole, roleName))
            throw new ForbiddenException($"You cannot create a {roleName} account.");

        if (string.Equals(roleName, Roles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Role", "The SuperAdmin account is created once during setup and cannot be duplicated.");

        var role = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Name == roleName && r.IsActive, ct)
            ?? throw new ValidationException("Role", "Role does not exist or is inactive.");

        if (!string.IsNullOrWhiteSpace(request.Pin) && !Roles.CanUsePin(roleName))
            throw new ValidationException("Pin", "Owner and Manager accounts sign in with a password only.");

        if (UsesPassword(roleName) && string.IsNullOrWhiteSpace(request.Password))
            throw new ValidationException("Password", "Set a password so this account can sign in.");

        var assignment = await ResolveBranchAssignmentAsync(roleName, request.BranchId, request.BranchIds, ct);
        var defaultShifts = await ResolveDefaultShiftsAsync(
            request.ShiftIds, roleName, ShiftBranchIds(roleName, assignment.HomeBranchId, assignment.BranchIds), ct);

        var user = new User
        {
            Id = Guid.NewGuid(),
            RestaurantId = assignment.RestaurantId,
            BranchId = assignment.HomeBranchId,
            FullName = request.FullName.Trim(),
            Username = username,
            Phone = request.Phone.TrimToNull(),
            Role = ParseLegacyRole(roleName),
            RoleId = role.Id,
            RoleEntity = role,
            PinHash = string.IsNullOrWhiteSpace(request.Pin) ? null : CredentialHasher.Hash(request.Pin),
            PasswordHash = string.IsNullOrWhiteSpace(request.Password) ? null : CredentialHasher.Hash(request.Password),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.ShiftAssignments = defaultShifts
            .Select(shift => new UserShift { UserId = user.Id, ShiftId = shift.Id, Shift = shift })
            .ToList();
        user.Branches = IsManagerRole(roleName)
            ? assignment.BranchIds.Select(branchId => new UserBranch { UserId = user.Id, BranchId = branchId }).ToList()
            : new List<UserBranch>();

        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(ct);
        return MapToResponse(user);
    }

    public async Task<PagedResponse<UserResponse>> GetUsersAsync(UserListRequest request, CancellationToken ct = default)
    {
        var query = _dbContext.Users.AsNoTracking()
            .Include(u => u.RoleEntity)
            .Include(u => u.Branches)
            .Include(u => u.ShiftAssignments).ThenInclude(a => a.Shift)
            .Where(u => u.RoleEntity == null ? u.Role != UserRole.SuperAdmin : u.RoleEntity.Name != Roles.SuperAdmin)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Role))
            query = query.Where(u => u.RoleEntity != null && u.RoleEntity.Name == request.Role);
        if (request.IsActive.HasValue)
            query = query.Where(u => u.IsActive == request.IsActive.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLower();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(search) ||
                u.Username.Contains(search) ||
                (u.Phone != null && u.Phone.Contains(search)));
        }

        query = request.SortDesc ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt);
        var paged = await query.ToPagedResponseAsync(request, ct);
        return PagedResponse<UserResponse>.Ok(paged.Data.Select(MapToResponse).ToList(), paged.Pagination);
    }

    public async Task<UserResponse> GetUserByIdAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _dbContext.Users
            .Include(u => u.RoleEntity)
            .Include(u => u.Branches)
            .Include(u => u.ShiftAssignments).ThenInclude(a => a.Shift)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User", userId);
        return MapToResponse(user);
    }

    public async Task<UserResponse> UpdateUserAsync(Guid userId, UpdateUserRequest request, CancellationToken ct = default)
    {
        var user = await _dbContext.Users
            .Include(u => u.RoleEntity)
            .Include(u => u.Branches)
            .Include(u => u.ShiftAssignments).ThenInclude(a => a.Shift)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User", userId);

        var originalRoleName = user.RoleEntity?.Name ?? user.Role.ToString();
        if (!RoleHierarchy.CanManage(ActorRole, originalRoleName))
            throw new ForbiddenException("You cannot modify an account at or above your own role.");

        if (!string.IsNullOrWhiteSpace(request.FullName)) user.FullName = request.FullName.Trim();
        if (!string.IsNullOrWhiteSpace(request.Username))
        {
            var username = request.Username.Trim().ToLowerInvariant();
            if (username != user.Username)
            {
                if (await _dbContext.Users.IgnoreQueryFilters()
                        .AnyAsync(u => u.Username == username && u.Id != userId, ct))
                    throw new ConflictException("User", "Username", username);
                user.Username = username;
            }
        }
        if (request.Phone is not null)
        {
            var phone = request.Phone.Trim();
            user.Phone = string.IsNullOrEmpty(phone) ? null : phone;
        }

        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            var roleName = request.Role.Trim();

            if (!RoleHierarchy.CanAssign(ActorRole, roleName))
                throw new ForbiddenException($"You cannot assign the {roleName} role.");

            if (string.Equals(roleName, Roles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("Role", "The SuperAdmin role cannot be assigned.");

            var role = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Name == roleName && r.IsActive, ct)
                ?? throw new ValidationException("Role", "Role does not exist or is inactive.");
            user.RoleId = role.Id;
            user.RoleEntity = role;
            user.Role = ParseLegacyRole(roleName);
        }

        var finalRoleName = user.RoleEntity?.Name ?? user.Role.ToString();
        var roleChanged = !string.Equals(originalRoleName, finalRoleName, StringComparison.OrdinalIgnoreCase);

        var restaurantId = user.RestaurantId ?? _tenantContext.RestaurantId;
        if (restaurantId == Guid.Empty)
            throw new ValidationException("BranchId", "Select a restaurant before managing staff.");

        await ApplyBranchChangesAsync(user, restaurantId, finalRoleName, roleChanged, request, ct);

        var requestedShiftIds = IsUnscheduledRole(finalRoleName)
            ? new List<Guid>()
            : request.ShiftIds ?? user.ShiftAssignments.Select(a => a.ShiftId).ToList();

        var shiftBranchIds = ShiftBranchIds(finalRoleName, user.BranchId, user.Branches.Select(b => b.BranchId).ToList());
        var defaultShifts = await ResolveDefaultShiftsAsync(requestedShiftIds, finalRoleName, shiftBranchIds, ct);

        // Diff the assignments instead of clearing them; removing and re-adding
        // the same key in one SaveChanges trips EF's identity map.
        var desiredIds = defaultShifts.Select(shift => shift.Id).ToHashSet();
        foreach (var assignment in user.ShiftAssignments.Where(a => !desiredIds.Contains(a.ShiftId)).ToList())
        {
            _dbContext.UserShifts.Remove(assignment);
            user.ShiftAssignments.Remove(assignment);
        }

        var existingIds = user.ShiftAssignments.Select(a => a.ShiftId).ToHashSet();
        foreach (var shift in defaultShifts.Where(shift => !existingIds.Contains(shift.Id)))
            user.ShiftAssignments.Add(new UserShift { UserId = user.Id, ShiftId = shift.Id, Shift = shift });

        var credentialsChanged = false;
        if (!string.IsNullOrWhiteSpace(request.Pin) && !Roles.CanUsePin(finalRoleName))
            throw new ValidationException("Pin", "Owner and Manager accounts sign in with a password only.");
        if (!Roles.CanUsePin(finalRoleName) && user.PinHash is not null)
        {
            // Promoted to a privileged role: the old floor PIN must stop working.
            user.PinHash = null;
            credentialsChanged = true;
        }
        if (!string.IsNullOrWhiteSpace(request.Pin))
        {
            user.PinHash = CredentialHasher.Hash(request.Pin);
            credentialsChanged = true;
        }
        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = CredentialHasher.Hash(request.Password);
            credentialsChanged = true;
        }

        if (UsesPassword(finalRoleName) && string.IsNullOrEmpty(user.PasswordHash))
            throw new ValidationException("Password", "This account has no password yet. Set one so the member can sign in.");

        user.UpdatedAt = DateTime.UtcNow;
        if (credentialsChanged || roleChanged)
            await _dbContext.RevokeActiveRefreshTokensAsync(user.Id, RefreshTokenRevokeReasons.UpdatedByAdministrator, ct);
        await _dbContext.SaveChangesAsync(ct);

        return MapToResponse(user);
    }

    public async Task<UserResponse> UpdateUserStatusAsync(Guid userId, UpdateUserStatusRequest request, CancellationToken ct = default)
    {
        var user = await _dbContext.Users
            .Include(u => u.RoleEntity)
            .Include(u => u.Branches)
            .Include(u => u.ShiftAssignments).ThenInclude(a => a.Shift)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new NotFoundException("User", userId);

        if (!RoleHierarchy.CanManage(ActorRole, user.RoleEntity?.Name ?? user.Role.ToString()))
            throw new ForbiddenException("You cannot change the status of an account at or above your own role.");

        if (!request.IsActive && userId == _currentUserService.UserId)
            throw new ForbiddenException("You cannot deactivate your own account.");

        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;

        if (!request.IsActive)
            await _dbContext.RevokeActiveRefreshTokensAsync(userId, RefreshTokenRevokeReasons.AccountDeactivated, ct);
        await _dbContext.SaveChangesAsync(ct);
        return MapToResponse(user);
    }

    /// <summary>
    /// Resolves who works where. Single-branch roles keep one home branch, owners can use every
    /// branch of the restaurant (BranchId is only their sign-in default), and managers carry a
    /// set of assigned branches plus a home branch.
    /// </summary>
    private async Task<(Guid RestaurantId, Guid? HomeBranchId, List<Guid> BranchIds)> ResolveBranchAssignmentAsync(
        string roleName,
        Guid? branchId,
        IReadOnlyCollection<Guid>? branchIds,
        CancellationToken ct)
    {
        var restaurantId = _tenantContext.RestaurantId;
        if (restaurantId == Guid.Empty)
            throw new ValidationException("BranchId", "Select a restaurant before managing staff.");

        var requested = (branchIds ?? Array.Empty<Guid>()).Where(id => id != Guid.Empty).Distinct().ToList();
        var headerBranchId = _tenantContext.BranchId != Guid.Empty ? (Guid?)_tenantContext.BranchId : null;

        if (!SupportsMultipleBranches(roleName))
        {
            if (requested.Count > 1)
                throw new ValidationException("BranchIds", "Only owners and managers can be assigned to multiple branches.");

            var single = branchId is { } chosen && chosen != Guid.Empty ? chosen
                : requested.Count == 1 ? requested[0]
                : headerBranchId;
            if (single is { } resolved)
                await EnsureActiveBranchAsync(restaurantId, resolved, ct);
            return (restaurantId, single, new List<Guid>());
        }

        if (IsOwnerRole(roleName))
        {
            // Owners reach every branch; BranchId only decides where they land at sign-in.
            var home = branchId is { } chosen && chosen != Guid.Empty ? chosen : requested.FirstOrDefault();
            Guid? resolved = home != Guid.Empty ? home : headerBranchId;
            if (resolved is { } ownerHome)
                await EnsureActiveBranchAsync(restaurantId, ownerHome, ct);
            return (restaurantId, resolved, new List<Guid>());
        }

        // Manager: at least one branch, and as many as needed.
        if (requested.Count == 0)
        {
            var fallback = branchId is { } chosen && chosen != Guid.Empty ? chosen : headerBranchId;
            if (fallback is null)
                throw new ValidationException("BranchIds", "Choose at least one branch for a manager.");
            requested.Add(fallback.Value);
        }

        foreach (var id in requested)
            await EnsureActiveBranchAsync(restaurantId, id, ct);

        var primary = branchId is { } preferred && requested.Contains(preferred) ? preferred : requested[0];
        return (restaurantId, primary, requested);
    }

    private async Task ApplyBranchChangesAsync(
        User user,
        Guid restaurantId,
        string finalRoleName,
        bool roleChanged,
        UpdateUserRequest request,
        CancellationToken ct)
    {
        if (request.BranchIds is not null)
        {
            var requested = request.BranchIds.Where(id => id != Guid.Empty).Distinct().ToList();

            if (!SupportsMultipleBranches(finalRoleName))
            {
                if (requested.Count > 1)
                    throw new ValidationException("BranchIds", "Only owners and managers can be assigned to multiple branches.");

                if (requested.Count == 1)
                {
                    await EnsureActiveBranchAsync(restaurantId, requested[0], ct);
                    user.BranchId = requested[0];
                }
                else if (request.BranchId is null)
                {
                    user.BranchId = null;
                }
            }
            else if (IsOwnerRole(finalRoleName))
            {
                var home = request.BranchId is { } branchId && branchId != Guid.Empty
                    ? branchId
                    : requested.FirstOrDefault();
                if (home != Guid.Empty)
                {
                    await EnsureActiveBranchAsync(restaurantId, home, ct);
                    user.BranchId = home;
                }
            }
            else
            {
                if (requested.Count == 0)
                    throw new ValidationException("BranchIds", "Choose at least one branch for a manager.");

                foreach (var branchId in requested)
                    await EnsureActiveBranchAsync(restaurantId, branchId, ct);

                SetManagerBranches(user, requested, request.BranchId);
            }
        }
        else if (request.BranchId is { } newBranchId && newBranchId != Guid.Empty)
        {
            await EnsureActiveBranchAsync(restaurantId, newBranchId, ct);
            user.BranchId = newBranchId;
            if (IsManagerRole(finalRoleName) && user.Branches.All(b => b.BranchId != newBranchId))
                user.Branches.Add(new UserBranch { UserId = user.Id, BranchId = newBranchId });
        }

        if (!SupportsMultipleBranches(finalRoleName))
        {
            // Demoted to a single-branch role: keep only the home branch.
            if (user.BranchId is null && user.Branches.Count > 0)
                user.BranchId = user.Branches.OrderBy(b => b.BranchId).First().BranchId;
            ClearMemberships(user);
        }
        else if (IsOwnerRole(finalRoleName))
        {
            ClearMemberships(user);
        }
        else
        {
            // Manager: make sure the home branch is part of the assignment set.
            var home = user.BranchId ?? (_tenantContext.BranchId != Guid.Empty ? _tenantContext.BranchId : null);
            if (home is { } homeBranchId)
            {
                user.BranchId ??= homeBranchId;
                if (user.Branches.All(b => b.BranchId != homeBranchId))
                    user.Branches.Add(new UserBranch { UserId = user.Id, BranchId = homeBranchId });
            }
            if (user.Branches.Count == 0 && roleChanged)
                throw new ValidationException("BranchIds", "Choose at least one branch for a manager.");
        }
    }

    private void SetManagerBranches(User user, IReadOnlyCollection<Guid> branchIds, Guid? preferredHomeBranchId)
    {
        var desired = branchIds.ToHashSet();
        foreach (var membership in user.Branches.Where(b => !desired.Contains(b.BranchId)).ToList())
        {
            _dbContext.UserBranches.Remove(membership);
            user.Branches.Remove(membership);
        }
        foreach (var branchId in branchIds.Where(id => user.Branches.All(b => b.BranchId != id)))
            user.Branches.Add(new UserBranch { UserId = user.Id, BranchId = branchId });

        user.BranchId = preferredHomeBranchId is { } preferred && preferred != Guid.Empty && desired.Contains(preferred)
            ? preferred
            : user.BranchId is { } current && desired.Contains(current)
                ? current
                : branchIds.First();
    }

    private void ClearMemberships(User user)
    {
        foreach (var membership in user.Branches.ToList())
        {
            _dbContext.UserBranches.Remove(membership);
            user.Branches.Remove(membership);
        }
    }

    private List<Guid> ShiftBranchIds(string roleName, Guid? homeBranchId, IEnumerable<Guid> assignedBranchIds)
    {
        var branchIds = new List<Guid>();
        if (IsManagerRole(roleName))
        {
            branchIds.AddRange(assignedBranchIds);
            if (homeBranchId is { } home && !branchIds.Contains(home))
                branchIds.Add(home);
        }
        else
        {
            var single = homeBranchId ?? (_tenantContext.BranchId != Guid.Empty ? _tenantContext.BranchId : null);
            if (single is { } branchId)
                branchIds.Add(branchId);
        }
        return branchIds.Distinct().ToList();
    }

    private async Task EnsureActiveBranchAsync(Guid restaurantId, Guid branchId, CancellationToken ct)
    {
        var active = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(b => b.Id == branchId && b.RestaurantId == restaurantId && b.IsActive, ct);

        if (!active)
            throw new ValidationException("BranchId", "Choose an active branch of this restaurant.");
    }

    private async Task<List<Shift>> ResolveDefaultShiftsAsync(
        IReadOnlyCollection<Guid> shiftIds,
        string roleName,
        IReadOnlyCollection<Guid> branchIds,
        CancellationToken ct)
    {
        var ids = shiftIds.Distinct().ToList();

        if (IsUnscheduledRole(roleName))
        {
            if (ids.Count > 0)
                throw new ValidationException("ShiftIds", "This role is not scheduled for shifts.");
            return new List<Shift>();
        }

        if (ids.Count == 0)
        {
            if (!IsManagerRole(roleName) &&
                !string.Equals(roleName, Roles.Storekeeper, StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("ShiftIds", "Choose at least one default shift for this role.");
            return new List<Shift>();
        }

        if (branchIds.Count == 0)
            throw new ValidationException("BranchId", "Choose a branch before assigning shifts.");

        // Old SQL Server compatibility levels lack OPENJSON, so filter in memory.
        var shifts = new List<Shift>();
        foreach (var branchId in branchIds)
        {
            var branchShifts = await _dbContext.Shifts
                .IgnoreQueryFilters()
                .Where(s => s.BranchId == branchId)
                .ToListAsync(ct);
            shifts.AddRange(branchShifts.Where(s => ids.Contains(s.Id)));
        }
        if (shifts.Count != ids.Count)
            throw new ValidationException("ShiftIds", "One of the selected shifts does not exist.");

        var inactive = shifts.FirstOrDefault(s => !s.IsActive);
        if (inactive is not null)
            throw new ValidationException("ShiftIds", $"The shift \"{inactive.Name}\" is inactive.");

        return shifts
            .OrderBy(s => s.StartMinutes)
            .ThenBy(s => s.Name)
            .ToList();
    }

    private static bool IsUnscheduledRole(string roleName) =>
        string.Equals(roleName, Roles.SuperAdmin, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(roleName, Roles.Owner, StringComparison.OrdinalIgnoreCase);

    private static UserResponse MapToResponse(User user)
    {
        var branchIds = user.Branches.Select(b => b.BranchId).Distinct().ToList();
        if (user.BranchId is { } home && !branchIds.Contains(home))
            branchIds.Insert(0, home);

        return new UserResponse
        {
            Id = user.Id,
            RestaurantId = user.RestaurantId,
            BranchId = user.BranchId,
            BranchIds = branchIds,
            FullName = user.FullName,
            Username = user.Username,
            Phone = user.Phone,
            Role = user.RoleEntity?.Name ?? user.Role.ToString(),
            IsActive = user.IsActive,
            HasPassword = !string.IsNullOrEmpty(user.PasswordHash),
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt,
            DefaultShifts = user.ShiftAssignments
                .Select(a => a.Shift)
                .Where(shift => shift is not null)
                .OrderBy(shift => shift.StartMinutes)
                .ThenBy(shift => shift.Name)
                .Select(shift => new UserDefaultShiftResponse
                {
                    Id = shift.Id,
                    Name = shift.Name,
                    StartMinutes = shift.StartMinutes,
                    EndMinutes = shift.EndMinutes
                })
                .ToList()
        };
    }
}

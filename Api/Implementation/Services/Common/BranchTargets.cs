using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Common;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Configuration;

namespace RestaurantManagement.Implementation.Services.Common;

public sealed record BranchTarget(Guid Id, string Name, string RestaurantName);

/// <summary>
/// Works out which other branches a configuration change also applies to. Queries on those
/// branches must ignore the tenant filter and use only the ids returned here.
/// </summary>
public static class BranchTargets
{
    /// <summary>The chosen branches, without the current one. Empty when only the current branch changes.</summary>
    public static async Task<List<BranchTarget>> ResolveOthersAsync(
        RestaurantDbContext db,
        ICurrentUserService currentUser,
        BranchTargetRequest request,
        CancellationToken ct)
    {
        var current = db.TenantBranchId;
        var chosen = (request.BranchIds ?? []).Where(id => id != current).ToHashSet();
        if (!request.AllBranches && chosen.Count == 0)
            return [];

        // Everyone else works in a single branch and cannot reach the others.
        if (currentUser.Role is not (Roles.Owner or Roles.SuperAdmin))
            throw new ForbiddenException("Only the owner can change settings for other branches.");

        var restaurantId = db.TenantRestaurantId;
        if (restaurantId == Guid.Empty || current == Guid.Empty)
            throw new ValidationException("BranchIds", "Choose the branch you are working in first.");

        var others = await db.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.RestaurantId == restaurantId && b.IsActive && b.Id != current)
            .OrderBy(b => b.Name)
            .Select(b => new BranchTarget(b.Id, b.Name, b.Restaurant.Name))
            .ToListAsync(ct);

        if (request.AllBranches)
            return others;

        var targets = others.Where(b => chosen.Contains(b.Id)).ToList();
        if (targets.Count != chosen.Count)
            throw new ValidationException("BranchIds", "A chosen branch does not exist or is switched off. Reload the page.");
        return targets;
    }

    /// <summary>The settings row of each chosen branch, created when the branch has none yet.</summary>
    public static async Task<List<RestaurantSettings>> LoadSettingsAsync(
        RestaurantDbContext db,
        IReadOnlyCollection<BranchTarget> targets,
        CancellationToken ct)
    {
        if (targets.Count == 0)
            return [];

        var ids = targets.Select(t => t.Id).ToList();
        var rows = await db.RestaurantSettings
            .IgnoreQueryFilters()
            .Where(s => ids.Contains(s.BranchId))
            .ToListAsync(ct);

        foreach (var target in targets.Where(t => rows.All(s => s.BranchId != t.Id)))
        {
            var created = new RestaurantSettings
            {
                Id = Guid.NewGuid(),
                BranchId = target.Id,
                RestaurantName = target.RestaurantName,
                BranchName = target.Name
            };
            db.RestaurantSettings.Add(created);
            rows.Add(created);
        }

        return rows;
    }
}

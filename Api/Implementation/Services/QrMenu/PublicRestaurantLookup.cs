using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using RestaurantManagement.Infrustructure.Common.Extensions;

namespace RestaurantManagement.Implementation.Services.QrMenu;

/// <summary>
/// Shared lookups for the anonymous public menu endpoints, which carry no tenant:
/// every query ignores tenant filters and scopes itself explicitly.
/// </summary>
internal static class PublicRestaurantLookup
{
    /// <summary>Finds an active restaurant by slug; suspended or unknown ones are not found.</summary>
    public static async Task<Restaurant> LoadActiveAsync(RestaurantDbContext db, string slug, CancellationToken ct)
    {
        var normalized = (slug ?? string.Empty).Trim().ToLowerInvariant();
        var restaurant = normalized.Length == 0
            ? null
            : await db.Restaurants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Slug == normalized, ct);

        if (restaurant is null || !restaurant.IsActive)
            throw new NotFoundException("This menu is not available.");

        return restaurant;
    }

    /// <summary>
    /// Like <see cref="LoadActiveAsync"/>, but also requires the SuperAdmin to have
    /// enabled online services (ordering and booking) for the restaurant.
    /// </summary>
    public static async Task<Restaurant> LoadWithOnlineServicesAsync(RestaurantDbContext db, string slug, CancellationToken ct)
    {
        var restaurant = await LoadActiveAsync(db, slug, ct);
        if (!restaurant.OnlineServicesAllowed)
            throw new ConflictException(
                "Online ordering and booking are not available for this restaurant. Please ask a staff member.");

        return restaurant;
    }

    /// <summary>Resolves the branch a customer chose, by id or code, or the only active branch.</summary>
    public static async Task<Guid> ResolveBranchAsync(
        RestaurantDbContext db, Guid restaurantId, Guid? branchId, string? branchCode, CancellationToken ct)
    {
        var branches = await db.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.RestaurantId == restaurantId && b.IsActive)
            .Select(b => new { b.Id, b.Code })
            .ToListAsync(ct);

        if (branchId is { } id)
        {
            return branches.Any(b => b.Id == id)
                ? id
                : throw new ValidationException("BranchId", "Choose a valid branch.");
        }

        var code = branchCode.TrimToNull();
        if (code is not null)
        {
            var match = branches.FirstOrDefault(b => string.Equals(b.Code, code, StringComparison.OrdinalIgnoreCase));
            return match?.Id ?? throw new ValidationException("BranchCode", "Choose a valid branch.");
        }

        return branches.Count switch
        {
            1 => branches[0].Id,
            0 => throw new NotFoundException("This menu is not available."),
            _ => throw new ValidationException("BranchId", "Choose a branch.")
        };
    }

    /// <summary>Checks that a branch belongs to the restaurant (used before showing a customer their request).</summary>
    public static Task<bool> BranchBelongsAsync(RestaurantDbContext db, Guid branchId, Guid restaurantId, CancellationToken ct)
        => db.Branches.IgnoreQueryFilters().AnyAsync(b => b.Id == branchId && b.RestaurantId == restaurantId, ct);

    public static string NewCode(string prefix)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> chars = stackalloc char[5];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = alphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(alphabet.Length)];
        return $"{prefix}-{new string(chars)}";
    }
}

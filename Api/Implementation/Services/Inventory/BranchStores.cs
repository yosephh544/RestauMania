using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Inventory;

namespace RestaurantManagement.Implementation.Services.Inventory;

/// <summary>Which stores a branch uses, and which one its orders and purchases go to.</summary>
public static class BranchStores
{
    public const string MissingStoreMessage =
        "This branch has no store yet. Someone allowed to set up stores can add one under Inventory, Stores.";

    /// <summary>Active stores of the current branch, in the order the owner added them.</summary>
    public static IQueryable<InventoryLocation> Available(RestaurantDbContext db)
    {
        var branchId = db.TenantBranchId;
        var unscoped = db.TenantFiltersDisabled;
        return db.InventoryLocations
            .Where(l => l.IsActive && (unscoped || l.AllBranches || l.Branches.Any(b => b.BranchId == branchId)))
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Name);
    }

    public static async Task<InventoryLocation?> ForOrdersAsync(RestaurantDbContext db, CancellationToken ct)
        => await PickAsync(db, s => s.InventoryOrderStoreId, ct);

    public static async Task<InventoryLocation?> ForPurchasesAsync(RestaurantDbContext db, CancellationToken ct)
        => await PickAsync(db, s => s.InventoryPurchaseStoreId, ct);

    /// <summary>The chosen store when the branch can still use it, otherwise its first store.</summary>
    public static T? Choose<T>(IReadOnlyCollection<T> available, Func<T, Guid> id, Guid? chosen) where T : class
        => available.FirstOrDefault(s => id(s) == chosen) ?? available.FirstOrDefault();

    /// <summary>
    /// Adds a store with an empty balance for every item, so the whole catalogue shows up in it.
    /// The caller saves.
    /// </summary>
    public static async Task<InventoryLocation> AddAsync(
        RestaurantDbContext db,
        Guid restaurantId,
        string name,
        bool allBranches,
        IEnumerable<Guid> branchIds,
        CancellationToken ct)
    {
        var last = await db.InventoryLocations
            .IgnoreQueryFilters()
            .Where(l => l.RestaurantId == restaurantId)
            .MaxAsync(l => (int?)l.SortOrder, ct) ?? 0;
        var itemIds = await db.InventoryItems
            .IgnoreQueryFilters()
            .Where(i => i.RestaurantId == restaurantId)
            .Select(i => i.Id)
            .ToListAsync(ct);

        var store = new InventoryLocation
        {
            Id = Guid.NewGuid(),
            RestaurantId = restaurantId,
            Name = name,
            AllBranches = allBranches,
            SortOrder = last + 1,
            IsActive = true
        };
        if (!allBranches)
        {
            foreach (var branchId in branchIds.Distinct())
                store.Branches.Add(new InventoryLocationBranch { LocationId = store.Id, BranchId = branchId });
        }
        foreach (var itemId in itemIds)
        {
            store.Balances.Add(new InventoryBalance
            {
                Id = Guid.NewGuid(),
                RestaurantId = restaurantId,
                ItemId = itemId,
                LocationId = store.Id
            });
        }

        db.InventoryLocations.Add(store);
        return store;
    }

    /// <summary>Gives a new branch its own store, unless a store for all branches already covers it. The caller saves.</summary>
    public static async Task AddForNewBranchAsync(
        RestaurantDbContext db, Guid restaurantId, Guid branchId, string name, CancellationToken ct)
    {
        var stores = await db.InventoryLocations
            .IgnoreQueryFilters()
            .Where(l => l.RestaurantId == restaurantId)
            .Select(l => new { l.Name, Covers = l.IsActive && l.AllBranches })
            .ToListAsync(ct);
        if (stores.Any(s => s.Covers))
            return;

        var baseName = name.Length > 70 ? name[..70].TrimEnd() : name;
        var unique = baseName;
        for (var n = 2; stores.Any(s => string.Equals(s.Name, unique, StringComparison.OrdinalIgnoreCase)); n++)
            unique = $"{baseName} ({n})";

        await AddAsync(db, restaurantId, unique, allBranches: false, [branchId], ct);
    }

    private static async Task<InventoryLocation?> PickAsync(
        RestaurantDbContext db, Func<RestaurantSettings, Guid?> choice, CancellationToken ct)
    {
        var settings = await db.RestaurantSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var stores = await Available(db).AsNoTracking().ToListAsync(ct);
        return Choose(stores, s => s.Id, settings is null ? null : choice(settings));
    }
}

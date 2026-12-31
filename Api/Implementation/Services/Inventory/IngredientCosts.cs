using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Implementation.Services.Inventory;

/// <summary>
/// Resolves the current unit cost of inventory ingredients for recipe costing:
/// the orders store's moving average first, then the average across stocked
/// stores, then any known average, then the latest purchase price paid.
/// </summary>
public static class IngredientCosts
{
    public static async Task<Dictionary<Guid, decimal>> LoadAsync(
        RestaurantDbContext db,
        IEnumerable<Guid> itemIds,
        CancellationToken ct = default)
    {
        var ids = itemIds.Distinct().ToList();
        var costs = new Dictionary<Guid, decimal>();
        if (ids.Count == 0)
            return costs;

        var orderStoreId = (await BranchStores.ForOrdersAsync(db, ct))?.Id;
        var storeIds = await BranchStores.Available(db).Select(l => l.Id).ToListAsync(ct);

        var balances = await db.InventoryBalances
            .AsNoTracking()
            .Where(b => ids.Contains(b.ItemId) && storeIds.Contains(b.LocationId))
            .Select(b => new { b.ItemId, b.LocationId, b.Quantity, b.AverageCost })
            .ToListAsync(ct);

        foreach (var group in balances.GroupBy(b => b.ItemId))
        {
            // Orders consume from this store, so its moving average is the preferred cost.
            var orderStore = group.FirstOrDefault(b => b.LocationId == orderStoreId && b.AverageCost > 0);
            if (orderStore is not null)
            {
                costs[group.Key] = orderStore.AverageCost;
                continue;
            }

            var stocked = group.Where(b => b.Quantity > 0 && b.AverageCost > 0).ToList();
            if (stocked.Count > 0)
            {
                var quantity = stocked.Sum(b => b.Quantity);
                costs[group.Key] = Math.Round(stocked.Sum(b => b.Quantity * b.AverageCost) / quantity, 4);
                continue;
            }

            var known = group.FirstOrDefault(b => b.AverageCost > 0);
            if (known is not null)
                costs[group.Key] = known.AverageCost;
        }

        // Never costed into stock yet (for example bought but not transferred to
        // the store orders use): fall back to the most recent purchase price paid.
        var missing = ids.Where(id => costs.GetValueOrDefault(id) <= 0).ToList();
        if (missing.Count > 0)
        {
            var purchases = await db.PurchaseReceiptLines
                .AsNoTracking()
                .Where(l => missing.Contains(l.ItemId) && l.CostPerBaseUnit > 0)
                .OrderByDescending(l => l.Receipt.ReceivedAt)
                .Select(l => new { l.ItemId, l.CostPerBaseUnit })
                .ToListAsync(ct);

            foreach (var group in purchases.GroupBy(l => l.ItemId))
            {
                if (costs.GetValueOrDefault(group.Key) <= 0)
                    costs[group.Key] = group.First().CostPerBaseUnit;
            }
        }

        return costs;
    }
}

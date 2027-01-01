using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Orders;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Models.Orders;

namespace RestaurantManagement.Implementation.Services.Inventory;

/// <summary>
/// Turns a station "preparation started" event into ingredient movements. Consumed
/// quantities and unit costs are snapshotted, so later recipe or cost edits never
/// rewrite history. Stock is taken from the store the owner chose for the branch's orders;
/// other stores are only touched through explicit transfers.
/// </summary>
public class InventoryConsumptionService : IOrderInventoryService
{
    private static readonly string OrderItemReference = StockReferenceType.OrderItem.ToString();

    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUserService;

    public InventoryConsumptionService(RestaurantDbContext db, ICurrentUserService currentUserService)
    {
        _db = db;
        _currentUserService = currentUserService;
    }

    public async Task<List<StockWarningDto>> StageConsumptionAsync(
        Order order,
        IReadOnlyCollection<OrderItem> startedItems,
        CancellationToken ct = default)
    {
        var lines = startedItems
            .Where(i => i.ItemStatus != OrderItemStatus.Cancelled && i.Quantity > 0)
            .ToList();

        if (lines.Count == 0)
            return [];

        var settings = await _db.RestaurantSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        if (settings is null)
            return [];

        var allowed = await _db.Branches
            .IgnoreQueryFilters()
            .Where(b => b.Id == settings.BranchId)
            .Join(
                _db.Restaurants.IgnoreQueryFilters(),
                branch => branch.RestaurantId,
                restaurant => restaurant.Id,
                (_, restaurant) => restaurant.InventoryAllowed)
            .FirstOrDefaultAsync(ct);

        if (!allowed)
            return [];

        var menuItemIds = lines.Select(i => i.MenuItemId).Distinct().ToList();
        var recipe = await _db.MenuItemRecipeLines
            .AsNoTracking()
            .Include(l => l.InventoryItem).ThenInclude(i => i.BaseUnit)
            .Where(l => menuItemIds.Contains(l.MenuItemId))
            .ToListAsync(ct);

        if (recipe.Count == 0)
            return [];

        var startedIds = lines.Select(i => i.Id).ToList();
        var alreadyConsumed = await _db.StockTransactions
            .AsNoTracking()
            .Where(t => t.ReferenceType == OrderItemReference
                && t.ReferenceId != null
                && startedIds.Contains(t.ReferenceId.Value))
            .Select(t => t.ReferenceId!.Value)
            .Distinct()
            .ToListAsync(ct);

        var pending = lines.Where(i => !alreadyConsumed.Contains(i.Id)).ToList();
        if (pending.Count == 0)
            return [];

        var recipeByMenu = recipe.ToLookup(l => l.MenuItemId);
        var requirements = pending
            .SelectMany(item => recipeByMenu[item.MenuItemId]
                .Select(line => new { Line = line, Quantity = Math.Round(line.QuantityInBase * item.Quantity, 3) }))
            .Where(x => x.Quantity > 0)
            .ToList();

        if (requirements.Count == 0)
            return [];

        var store = await BranchStores.ForOrdersAsync(_db, ct)
            ?? throw new ConflictException(BranchStores.MissingStoreMessage);

        var itemIds = requirements.Select(r => r.Line.InventoryItemId).Distinct().ToList();
        var balances = await _db.InventoryBalances
            .Where(b => b.LocationId == store.Id && itemIds.Contains(b.ItemId))
            .ToDictionaryAsync(b => b.ItemId, b => b, ct);

        var totals = requirements
            .GroupBy(r => r.Line.InventoryItemId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        var warnings = new List<StockWarningDto>();
        foreach (var (itemId, required) in totals)
        {
            var available = balances.TryGetValue(itemId, out var onHand) ? onHand.Quantity : 0m;
            var item = requirements.First(r => r.Line.InventoryItemId == itemId).Line.InventoryItem;
            var isShort = available < required;

            if (isShort && settings.InventoryBlockNegativeStock)
            {
                var name = item?.Name ?? "Ingredient";
                var unit = item?.BaseUnit?.Code ?? string.Empty;
                throw new ValidationException(
                    "Stock",
                    $"Not enough {name} in {store.Name}: available {available:0.###} {unit}, required {required:0.###} {unit}.");
            }

            // The minimum is announced once, by the ticket that reaches it.
            var minimum = item?.MinQuantity ?? 0m;
            var reachedMinimum = minimum > 0 && available > minimum && available - required <= minimum;
            if (!isShort && !reachedMinimum)
                continue;

            warnings.Add(new StockWarningDto
            {
                ItemName = item?.Name ?? "Ingredient",
                ItemNameAm = item?.NameAm,
                StoreName = store.Name,
                UnitCode = item?.BaseUnit?.Code ?? string.Empty,
                Available = available,
                Required = required,
                MinQuantity = minimum,
                IsShort = isShort
            });
        }

        var now = DateTime.UtcNow;

        foreach (var item in pending)
        {
            foreach (var line in recipeByMenu[item.MenuItemId])
            {
                var quantity = Math.Round(line.QuantityInBase * item.Quantity, 3);
                if (quantity <= 0)
                    continue;

                if (!balances.TryGetValue(line.InventoryItemId, out var balance))
                {
                    balance = new InventoryBalance
                    {
                        Id = Guid.NewGuid(),
                        ItemId = line.InventoryItemId,
                        LocationId = store.Id
                    };
                    _db.InventoryBalances.Add(balance);
                    balances[line.InventoryItemId] = balance;
                }

                var unitCost = balance.AverageCost;
                balance.Quantity -= quantity;
                balance.UpdatedAt = now;

                _db.StockTransactions.Add(new StockTransaction
                {
                    Id = Guid.NewGuid(),
                    ItemId = line.InventoryItemId,
                    LocationId = store.Id,
                    Type = StockTransactionType.Consumption,
                    QuantityDelta = -quantity,
                    UnitCost = unitCost,
                    ReferenceType = OrderItemReference,
                    ReferenceId = item.Id,
                    Note = order.OrderNumber,
                    CreatedByUserId = _currentUserService.UserId,
                    CreatedAt = now
                });
            }
        }

        return warnings;
    }
}

using System.Data;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Common.Extensions;
using RestaurantManagement.Infrustructure.Enums;

namespace RestaurantManagement.Implementation.Services.Inventory;

public class InventoryCatalogService : IInventoryCatalogService
{
    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUserService;

    public InventoryCatalogService(RestaurantDbContext db, ICurrentUserService currentUserService)
    {
        _db = db;
        _currentUserService = currentUserService;
    }

    public async Task<List<InventoryCategoryDto>> GetCategoriesAsync(bool includeInactive, CancellationToken ct = default)
    {
        var query = _db.InventoryCategories.AsNoTracking();
        if (!includeInactive)
            query = query.Where(c => c.IsActive);

        var categories = await query
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .Select(c => new { Category = c, ItemCount = c.Items.Count })
            .ToListAsync(ct);

        return categories
            .Select(x => MapCategory(x.Category, x.ItemCount))
            .ToList();
    }

    public async Task<InventoryCategoryDto> CreateCategoryAsync(SaveInventoryCategoryRequest request, CancellationToken ct = default)
    {
        var name = RequireName(request.Name, "Name");
        await EnsureCategoryNameFreeAsync(name, null, ct);

        var category = new InventoryCategory
        {
            Id = Guid.NewGuid(),
            Name = name,
            NameAm = request.NameAm.TrimToNull(),
            Description = request.Description.TrimToNull(),
            SortOrder = request.SortOrder,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _db.InventoryCategories.Add(category);
        await _db.SaveChangesAsync(ct);
        return MapCategory(category, 0);
    }

    public async Task<InventoryCategoryDto> UpdateCategoryAsync(Guid id, SaveInventoryCategoryRequest request, CancellationToken ct = default)
    {
        var category = await _db.InventoryCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("InventoryCategory", id);

        var name = RequireName(request.Name, "Name");
        await EnsureCategoryNameFreeAsync(name, id, ct);

        category.Name = name;
        category.NameAm = request.NameAm.TrimToNull();
        category.Description = request.Description.TrimToNull();
        category.SortOrder = request.SortOrder;
        category.IsActive = request.IsActive;
        category.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        var itemCount = await _db.InventoryItems.CountAsync(i => i.CategoryId == id, ct);
        return MapCategory(category, itemCount);
    }

    public async Task<List<InventoryUnitDto>> GetUnitsAsync(CancellationToken ct = default)
    {
        var units = await _db.UnitsOfMeasure
            .AsNoTracking()
            .OrderBy(u => u.DisplayOrder)
            .ThenBy(u => u.Name)
            .ToListAsync(ct);

        return units.Select(MapUnit).ToList();
    }

    public async Task<InventoryUnitDto> CreateUnitAsync(CreateInventoryUnitRequest request, CancellationToken ct = default)
    {
        var code = RequireName(request.Code, "Code").ToUpperInvariant();
        var name = RequireName(request.Name, "Name");

        if (await _db.UnitsOfMeasure.AnyAsync(u => u.Code == code, ct))
            throw new ConflictException($"A unit with code '{code}' already exists.");

        var unit = new UnitOfMeasure
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = name,
            NameAm = request.NameAm.TrimToNull(),
            Kind = request.Kind,
            DisplayOrder = request.DisplayOrder,
            IsActive = true
        };

        _db.UnitsOfMeasure.Add(unit);
        await _db.SaveChangesAsync(ct);
        return MapUnit(unit);
    }

    public async Task<List<InventoryLocationDto>> GetLocationsAsync(CancellationToken ct = default)
    {
        var stores = await BranchStores.Available(_db).AsNoTracking().Include(l => l.Branches).ToListAsync(ct);
        var orders = await BranchStores.ForOrdersAsync(_db, ct);
        var purchases = await BranchStores.ForPurchasesAsync(_db, ct);
        var branchCount = await _db.Branches.CountAsync(b => b.IsActive, ct);

        return stores
            .Select(l => new InventoryLocationDto
            {
                Id = l.Id,
                Name = l.Name,
                IsShared = l.AllBranches ? branchCount > 1 : l.Branches.Count > 1,
                IsOrderStore = l.Id == orders?.Id,
                IsPurchaseStore = l.Id == purchases?.Id
            })
            .ToList();
    }

    public async Task<List<InventoryItemDto>> GetItemsAsync(InventoryItemsQuery query, CancellationToken ct = default)
    {
        var items = _db.InventoryItems
            .AsNoTracking()
            .Include(i => i.Category)
            .Include(i => i.BaseUnit)
            .Include(i => i.Units).ThenInclude(u => u.Unit)
            .AsQueryable();

        if (!query.IncludeInactive)
            items = items.Where(i => i.IsActive);

        if (query.CategoryId.HasValue)
            items = items.Where(i => i.CategoryId == query.CategoryId.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            items = items.Where(i =>
                i.Name.Contains(search) ||
                (i.NameAm != null && i.NameAm.Contains(search)) ||
                (i.Sku != null && i.Sku.Contains(search)));
        }

        var results = await items
            .OrderBy(i => i.Category.SortOrder)
            .ThenBy(i => i.Name)
            .ToListAsync(ct);

        return results.Select(MapItem).ToList();
    }

    public async Task<InventoryItemDto> GetItemAsync(Guid id, CancellationToken ct = default)
    {
        var item = await LoadItemAsync(id, ct);
        return MapItem(item);
    }

    public async Task<InventoryItemDto> CreateItemAsync(SaveInventoryItemRequest request, CancellationToken ct = default)
    {
        var name = RequireName(request.Name, "Name");
        var category = await _db.InventoryCategories.FirstOrDefaultAsync(c => c.Id == request.CategoryId, ct)
            ?? throw new NotFoundException("InventoryCategory", request.CategoryId);
        var baseUnit = await _db.UnitsOfMeasure.FirstOrDefaultAsync(u => u.Id == request.BaseUnitId, ct)
            ?? throw new NotFoundException("UnitOfMeasure", request.BaseUnitId);

        if (request.MinQuantity < 0)
            throw new ValidationException("MinQuantity", "The minimum stock level cannot be negative.");

        var sku = request.Sku.TrimToNull();
        if (sku is not null && await _db.InventoryItems.AnyAsync(i => i.Sku == sku, ct))
            throw new ConflictException($"SKU '{sku}' is already used by another item.");

        var units = await LoadUnitDictionaryAsync(ct);
        var itemUnits = NormalizeUnits(request.Units, baseUnit, units);

        var item = new InventoryItem
        {
            Id = Guid.NewGuid(),
            CategoryId = category.Id,
            Category = category,
            Name = name,
            NameAm = request.NameAm.TrimToNull(),
            Sku = sku,
            Notes = request.Notes.TrimToNull(),
            BaseUnitId = baseUnit.Id,
            BaseUnit = baseUnit,
            MinQuantity = request.MinQuantity,
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var (unit, factor, isDefaultPurchase) in itemUnits)
        {
            item.Units.Add(new InventoryItemUnit
            {
                Id = Guid.NewGuid(),
                ItemId = item.Id,
                UnitId = unit.Id,
                Unit = unit,
                FactorToBase = factor,
                IsDefaultPurchase = isDefaultPurchase
            });
        }

        // Every store of the restaurant: items are shared by all branches.
        var locations = await _db.InventoryLocations.ToListAsync(ct);

        foreach (var location in locations)
        {
            item.Balances.Add(new InventoryBalance
            {
                Id = Guid.NewGuid(),
                ItemId = item.Id,
                LocationId = location.Id,
                Quantity = 0m,
                AverageCost = 0m,
                UpdatedAt = DateTime.UtcNow
            });
        }

        _db.InventoryItems.Add(item);
        await _db.SaveChangesAsync(ct);
        return MapItem(item);
    }

    public async Task<InventoryItemDto> UpdateItemAsync(Guid id, SaveInventoryItemRequest request, CancellationToken ct = default)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await UpdateItemOnceAsync(id, request, ct);
            }
            catch (DbUpdateConcurrencyException) when (attempt == 0)
            {
                // A parallel save replaced this item's rows (for example a double
                // submit). Start from a clean snapshot and apply the same edit once more.
                _db.ChangeTracker.Clear();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException(
                    "This item was changed by another save. Reload the page and try again.");
            }
        }
    }

    private async Task<InventoryItemDto> UpdateItemOnceAsync(
        Guid id, SaveInventoryItemRequest request, CancellationToken ct)
    {
        var item = await LoadItemAsync(id, ct);

        var name = RequireName(request.Name, "Name");
        var category = await _db.InventoryCategories.FirstOrDefaultAsync(c => c.Id == request.CategoryId, ct)
            ?? throw new NotFoundException("InventoryCategory", request.CategoryId);
        var baseUnit = await _db.UnitsOfMeasure.FirstOrDefaultAsync(u => u.Id == request.BaseUnitId, ct)
            ?? throw new NotFoundException("UnitOfMeasure", request.BaseUnitId);

        if (request.MinQuantity < 0)
            throw new ValidationException("MinQuantity", "The minimum stock level cannot be negative.");

        var sku = request.Sku.TrimToNull();
        if (sku is not null && await _db.InventoryItems.AnyAsync(i => i.Sku == sku && i.Id != id, ct))
            throw new ConflictException($"SKU '{sku}' is already used by another item.");

        if (baseUnit.Id != item.BaseUnitId)
        {
            var hasMovements = await _db.StockTransactions.AnyAsync(t => t.ItemId == id, ct);
            var hasStock = await _db.InventoryBalances.AnyAsync(b => b.ItemId == id && b.Quantity != 0m, ct);
            if (hasMovements || hasStock)
                throw new ConflictException(
                    "The base unit cannot change once stock or movements exist for this item.");
        }

        var units = await LoadUnitDictionaryAsync(ct);
        var itemUnits = NormalizeUnits(request.Units, baseUnit, units);

        item.CategoryId = category.Id;
        item.Category = category;
        item.Name = name;
        item.NameAm = request.NameAm.TrimToNull();
        item.Sku = sku;
        item.Notes = request.Notes.TrimToNull();
        item.BaseUnitId = baseUnit.Id;
        item.BaseUnit = baseUnit;
        item.MinQuantity = request.MinQuantity;
        item.IsActive = request.IsActive;
        item.UpdatedAt = DateTime.UtcNow;

        // Diff the unit rows instead of deleting and recreating them, so an
        // unchanged conversion keeps its identity and never races a parallel save.
        var desired = itemUnits.ToDictionary(u => u.Unit.Id);

        foreach (var stale in item.Units.Where(u => !desired.ContainsKey(u.UnitId)).ToList())
        {
            item.Units.Remove(stale);
            _db.InventoryItemUnits.Remove(stale);
        }

        foreach (var (unit, factor, isDefaultPurchase) in itemUnits)
        {
            var row = item.Units.FirstOrDefault(u => u.UnitId == unit.Id);
            if (row is null)
            {
                row = new InventoryItemUnit
                {
                    Id = Guid.NewGuid(),
                    ItemId = item.Id,
                    UnitId = unit.Id,
                    Unit = unit
                };
                // Track through the DbSet so EF saves it as an INSERT. Adding it to the
                // loaded collection alone makes EF treat the pre-set key as an existing
                // row and issue a 0-row UPDATE, failing every save as a concurrency error.
                _db.InventoryItemUnits.Add(row);
            }

            row.FactorToBase = factor;
            row.IsDefaultPurchase = isDefaultPurchase;
        }

        await _db.SaveChangesAsync(ct);
        return MapItem(item);
    }

    public async Task<List<InventoryBalanceDto>> GetBalancesAsync(InventoryStockQuery query, CancellationToken ct = default)
    {
        var location = await FindLocationAsync(query.LocationId, ct);

        var balances = _db.InventoryBalances
            .AsNoTracking()
            .Include(b => b.Item).ThenInclude(i => i.Category)
            .Include(b => b.Item).ThenInclude(i => i.BaseUnit)
            .Where(b => b.LocationId == location.Id)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            balances = balances.Where(b =>
                b.Item.Name.Contains(search) ||
                (b.Item.NameAm != null && b.Item.NameAm.Contains(search)) ||
                (b.Item.Sku != null && b.Item.Sku.Contains(search)));
        }

        if (query.HideZero)
            balances = balances.Where(b => b.Quantity != 0m);

        var rows = await balances
            .OrderBy(b => b.Item.Category.SortOrder)
            .ThenBy(b => b.Item.Name)
            .ToListAsync(ct);

        if (query.LowOnly)
            rows = rows.Where(b => IsLow(b.Quantity, b.Item.MinQuantity)).ToList();

        return rows.Select(b => MapBalance(b, b.Item, location)).ToList();
    }

    public async Task<List<InventoryLowStockAlertDto>> GetLowStockAlertsAsync(CancellationToken ct = default)
    {
        var stores = await BranchStores.Available(_db).AsNoTracking().ToListAsync(ct);
        if (stores.Count == 0)
            return [];

        var storeIds = stores.Select(l => l.Id).ToList();
        var rows = await _db.InventoryBalances
            .AsNoTracking()
            .Include(b => b.Item).ThenInclude(i => i.BaseUnit)
            .Where(b => storeIds.Contains(b.LocationId)
                && b.Item.IsActive
                && (b.Quantity < 0 || (b.Item.MinQuantity > 0 && b.Quantity <= b.Item.MinQuantity)))
            .ToListAsync(ct);

        var storesById = stores.Select((store, index) => (store, index))
            .ToDictionary(x => x.store.Id, x => (x.store.Name, x.index));

        return rows
            .OrderBy(b => storesById[b.LocationId].index)
            .ThenBy(b => b.Item.Name)
            .Select(b => new InventoryLowStockAlertDto
            {
                LocationId = b.LocationId,
                LocationName = storesById[b.LocationId].Name,
                ItemId = b.ItemId,
                ItemName = b.Item.Name,
                ItemNameAm = b.Item.NameAm,
                Sku = b.Item.Sku,
                BaseUnitCode = b.Item.BaseUnit?.Code ?? string.Empty,
                Quantity = b.Quantity,
                MinQuantity = b.Item.MinQuantity
            })
            .ToList();
    }

    public async Task<InventoryBalanceDto> PostOpeningStockAsync(OpeningStockRequest request, CancellationToken ct = default)
    {
        if (request.Quantity <= 0)
            throw new ValidationException("Quantity", "The opening quantity must be greater than zero.");

        if (request.UnitCost < 0)
            throw new ValidationException("UnitCost", "The unit cost cannot be negative.");

        var item = await LoadItemAsync(request.ItemId, ct);
        var location = await FindLocationAsync(request.LocationId, ct);

        var itemUnit = item.Units.FirstOrDefault(u => u.UnitId == request.UnitId)
            ?? throw new ValidationException("UnitId", "The selected unit is not configured for this item.");

        var baseQuantity = Math.Round(request.Quantity * itemUnit.FactorToBase, 3);
        if (baseQuantity <= 0)
            throw new ValidationException("Quantity", "The converted quantity must be greater than zero.");

        var costPerBaseUnit = Math.Round(request.UnitCost / itemUnit.FactorToBase, 4);
        if (costPerBaseUnit < 0)
            throw new ValidationException("UnitCost", "The converted unit cost cannot be negative.");

        var now = DateTime.UtcNow;

        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
            : null;
        try
        {
            var balance = await _db.InventoryBalances
                .FirstOrDefaultAsync(b => b.ItemId == item.Id && b.LocationId == location.Id, ct);

            if (balance is null)
            {
                balance = new InventoryBalance
                {
                    Id = Guid.NewGuid(),
                    ItemId = item.Id,
                    LocationId = location.Id
                };
                _db.InventoryBalances.Add(balance);
            }

            var previousQuantity = balance.Quantity;
            var newQuantity = previousQuantity + baseQuantity;
            balance.AverageCost = newQuantity == 0m
                ? 0m
                : Math.Round(
                    ((previousQuantity * balance.AverageCost) + (baseQuantity * costPerBaseUnit)) / newQuantity,
                    4);
            balance.Quantity = newQuantity;
            balance.UpdatedAt = now;

            _db.StockTransactions.Add(new StockTransaction
            {
                Id = Guid.NewGuid(),
                ItemId = item.Id,
                LocationId = location.Id,
                Type = StockTransactionType.OpeningBalance,
                QuantityDelta = baseQuantity,
                UnitCost = costPerBaseUnit,
                ReferenceType = StockReferenceType.OpeningStock.ToString(),
                Note = request.Note.TrimToNull(),
                CreatedByUserId = _currentUserService.UserId,
                CreatedAt = now
            });

            await _db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);

            return MapBalance(balance, item, location);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction is not null) await transaction.RollbackAsync(ct);
            throw new ConflictException("Stock changed while posting. Reload and try again.");
        }
    }

    private async Task<InventoryItem> LoadItemAsync(Guid id, CancellationToken ct)
        => await _db.InventoryItems
               .Include(i => i.Category)
               .Include(i => i.BaseUnit)
               .Include(i => i.Units).ThenInclude(u => u.Unit)
               .FirstOrDefaultAsync(i => i.Id == id, ct)
           ?? throw new NotFoundException("InventoryItem", id);

    private async Task<InventoryLocation> FindLocationAsync(Guid id, CancellationToken ct)
        => await BranchStores.Available(_db).FirstOrDefaultAsync(l => l.Id == id, ct)
           ?? throw new NotFoundException("InventoryLocation", id);

    private async Task<Dictionary<Guid, UnitOfMeasure>> LoadUnitDictionaryAsync(CancellationToken ct)
        => await _db.UnitsOfMeasure
            .Where(u => u.IsActive)
            .ToDictionaryAsync(u => u.Id, u => u, ct);

    private static List<(UnitOfMeasure Unit, decimal Factor, bool IsDefaultPurchase)> NormalizeUnits(
        IReadOnlyCollection<InventoryItemUnitInput> inputs,
        UnitOfMeasure baseUnit,
        IReadOnlyDictionary<Guid, UnitOfMeasure> units)
    {
        var result = new Dictionary<Guid, (UnitOfMeasure Unit, decimal Factor, bool IsDefaultPurchase)>();

        foreach (var input in inputs)
        {
            if (!units.TryGetValue(input.UnitId, out var unit))
                throw new ValidationException("Units", "One of the selected units no longer exists.");

            if (result.ContainsKey(unit.Id))
                throw new ValidationException("Units", $"Unit '{unit.Code}' is listed more than once.");

            if (unit.Kind != baseUnit.Kind)
                throw new ValidationException(
                    "Units",
                    $"Unit '{unit.Code}' measures {unit.Kind}, which cannot convert to the base unit's {baseUnit.Kind}.");

            var factor = unit.Id == baseUnit.Id ? 1m : input.FactorToBase;
            if (factor <= 0)
                throw new ValidationException(
                    "Units",
                    $"The conversion factor for '{unit.Code}' must be greater than zero.");

            result[unit.Id] = (unit, factor, input.IsDefaultPurchase);
        }

        if (!result.ContainsKey(baseUnit.Id))
            result[baseUnit.Id] = (baseUnit, 1m, false);

        if (!result.Values.Any(v => v.IsDefaultPurchase))
        {
            var baseEntry = result[baseUnit.Id];
            result[baseUnit.Id] = (baseEntry.Unit, baseEntry.Factor, true);
        }

        return result.Values.ToList();
    }

    private async Task EnsureCategoryNameFreeAsync(string name, Guid? excludeId, CancellationToken ct)
    {
        var normalized = name.ToLower();
        var exists = await _db.InventoryCategories.AnyAsync(
            c => c.Name.ToLower() == normalized && (!excludeId.HasValue || c.Id != excludeId.Value),
            ct);

        if (exists)
            throw new ConflictException($"A category named '{name}' already exists.");
    }

    private static string RequireName(string? value, string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new ValidationException(field, "This field is required.");

        return trimmed;
    }


    private static InventoryCategoryDto MapCategory(InventoryCategory category, int itemCount) => new()
    {
        Id = category.Id,
        Name = category.Name,
        NameAm = category.NameAm,
        Description = category.Description,
        SortOrder = category.SortOrder,
        IsActive = category.IsActive,
        ItemCount = itemCount
    };

    private static InventoryUnitDto MapUnit(UnitOfMeasure unit) => new()
    {
        Id = unit.Id,
        Code = unit.Code,
        Name = unit.Name,
        NameAm = unit.NameAm,
        Kind = unit.Kind.ToWire(),
        DisplayOrder = unit.DisplayOrder,
        IsActive = unit.IsActive
    };

    private static InventoryItemDto MapItem(InventoryItem item) => new()
    {
        Id = item.Id,
        Name = item.Name,
        NameAm = item.NameAm,
        Sku = item.Sku,
        Notes = item.Notes,
        CategoryId = item.CategoryId,
        CategoryName = item.Category?.Name ?? string.Empty,
        BaseUnitId = item.BaseUnitId,
        BaseUnitCode = item.BaseUnit?.Code ?? string.Empty,
        BaseUnitName = item.BaseUnit?.Name ?? string.Empty,
        MinQuantity = item.MinQuantity,
        IsActive = item.IsActive,
        Units = item.Units
            .OrderByDescending(u => u.UnitId == item.BaseUnitId)
            .ThenBy(u => u.Unit?.Code)
            .Select(u => new InventoryItemUnitDto
            {
                UnitId = u.UnitId,
                Code = u.Unit?.Code ?? string.Empty,
                Name = u.Unit?.Name ?? string.Empty,
                Kind = u.Unit?.Kind.ToWire() ?? string.Empty,
                FactorToBase = u.FactorToBase,
                IsDefaultPurchase = u.IsDefaultPurchase
            })
            .ToList()
    };

    // Below zero is always low: preparation went ahead without enough stock.
    private static bool IsLow(decimal quantity, decimal minimum)
        => quantity < 0 || (minimum > 0 && quantity <= minimum);

    private static InventoryBalanceDto MapBalance(
        InventoryBalance balance,
        InventoryItem item,
        InventoryLocation location) => new()
    {
        ItemId = item.Id,
        ItemName = item.Name,
        ItemNameAm = item.NameAm,
        Sku = item.Sku,
        CategoryName = item.Category?.Name ?? string.Empty,
        LocationId = location.Id,
        LocationName = location.Name,
        BaseUnitCode = item.BaseUnit?.Code ?? string.Empty,
        Quantity = balance.Quantity,
        AverageCost = balance.AverageCost,
        StockValue = Math.Round(balance.Quantity * balance.AverageCost, 2),
        MinQuantity = item.MinQuantity,
        IsLow = IsLow(balance.Quantity, item.MinQuantity),
        IsActive = item.IsActive
    };
}

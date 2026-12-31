using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Models.Menu;

namespace RestaurantManagement.Implementation.Services.Inventory;

/// <summary>
/// Menu items may optionally have a recipe of inventory ingredients. Quantities are
/// stored per single menu item in the ingredient's base unit so consumption is a
/// straightforward multiplication by the ordered quantity.
/// </summary>
public class InventoryRecipeService : IInventoryRecipeService
{
    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public InventoryRecipeService(RestaurantDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<List<MenuItemRecipeDto>> GetRecipesAsync(RecipesQuery query, CancellationToken ct = default)
    {
        var menuItems = _db.MenuItems
            .AsNoTracking()
            .Include(m => m.Category)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            menuItems = menuItems.Where(m =>
                m.Name.Contains(search) ||
                (m.NameAm != null && m.NameAm.Contains(search)) ||
                (m.SKU != null && m.SKU.Contains(search)));
        }

        var items = await menuItems
            .OrderBy(m => m.Category.DisplayOrder)
            .ThenBy(m => m.Name)
            .ToListAsync(ct);

        var itemIds = items.Select(m => m.Id).ToList();
        var lines = await _db.MenuItemRecipeLines
            .AsNoTracking()
            .Include(l => l.InventoryItem).ThenInclude(i => i.BaseUnit)
            .Where(l => itemIds.Contains(l.MenuItemId))
            .ToListAsync(ct);

        var costs = await LoadItemCostsAsync(lines.Select(l => l.InventoryItemId), ct);
        var canViewMargin = _currentUser.HasPermission(Permissions.InventoryMarginView);
        var byMenuItem = lines.ToLookup(l => l.MenuItemId);

        var result = items
            .Select(item => Map(item, byMenuItem[item.Id].ToList(), costs, canViewMargin))
            .ToList();

        return query.LinkedOnly ? result.Where(r => r.HasRecipe).ToList() : result;
    }

    public async Task<MenuItemRecipeDto> GetRecipeAsync(Guid menuItemId, CancellationToken ct = default)
    {
        var item = await _db.MenuItems
            .AsNoTracking()
            .Include(m => m.Category)
            .FirstOrDefaultAsync(m => m.Id == menuItemId, ct)
            ?? throw new NotFoundException("MenuItem", menuItemId);

        var lines = await _db.MenuItemRecipeLines
            .AsNoTracking()
            .Include(l => l.InventoryItem).ThenInclude(i => i.BaseUnit)
            .Where(l => l.MenuItemId == menuItemId)
            .ToListAsync(ct);

        var costs = await LoadItemCostsAsync(lines.Select(l => l.InventoryItemId), ct);
        return Map(item, lines, costs, _currentUser.HasPermission(Permissions.InventoryMarginView));
    }

    public async Task<MenuItemRecipeDto> SaveRecipeAsync(
        Guid menuItemId,
        SaveRecipeRequest request,
        CancellationToken ct = default)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await SaveRecipeOnceAsync(menuItemId, request, ct);
            }
            catch (DbUpdateConcurrencyException) when (attempt == 0)
            {
                // A parallel save removed or replaced these lines (for example a double submit).
                _db.ChangeTracker.Clear();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("This recipe was changed by another save. Reload the page and try again.");
            }
        }
    }

    private async Task<MenuItemRecipeDto> SaveRecipeOnceAsync(
        Guid menuItemId,
        SaveRecipeRequest request,
        CancellationToken ct)
    {
        var item = await _db.MenuItems
            .Include(m => m.Category)
            .FirstOrDefaultAsync(m => m.Id == menuItemId, ct)
            ?? throw new NotFoundException("MenuItem", menuItemId);

        var inputs = request.Lines ?? new List<RecipeLineInput>();

        if (inputs.Any(l => l.QuantityInBase <= 0))
            throw new ValidationException("Lines", "Every ingredient quantity must be greater than zero.");

        if (inputs.Select(l => l.InventoryItemId).Distinct().Count() != inputs.Count)
            throw new ValidationException("Lines", "The same ingredient is listed more than once.");

        var inventoryIds = inputs.Select(l => l.InventoryItemId).Distinct().ToList();
        var inventoryItems = await _db.InventoryItems
            .Include(i => i.BaseUnit)
            .Where(i => inventoryIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i, ct);

        if (inventoryItems.Count != inventoryIds.Count)
            throw new ValidationException("Lines", "One of the selected ingredients no longer exists.");

        if (inventoryItems.Values.Any(i => !i.IsActive))
            throw new ValidationException("Lines", "Inactive ingredients cannot be added to a recipe.");

        var desired = inputs.ToDictionary(
            l => l.InventoryItemId,
            l => Math.Round(l.QuantityInBase, 3));

        var existing = await _db.MenuItemRecipeLines
            .Where(l => l.MenuItemId == menuItemId)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;

        foreach (var stale in existing.Where(l => !desired.ContainsKey(l.InventoryItemId)))
            _db.MenuItemRecipeLines.Remove(stale);

        foreach (var (inventoryItemId, quantity) in desired)
        {
            var line = existing.FirstOrDefault(l => l.InventoryItemId == inventoryItemId);
            if (line is null)
            {
                _db.MenuItemRecipeLines.Add(new MenuItemRecipeLine
                {
                    Id = Guid.NewGuid(),
                    MenuItemId = menuItemId,
                    InventoryItemId = inventoryItemId,
                    QuantityInBase = quantity,
                    CreatedAt = now
                });
                continue;
            }

            if (line.QuantityInBase != quantity)
            {
                line.QuantityInBase = quantity;
                line.UpdatedAt = now;
            }
        }

        item.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var lines = await _db.MenuItemRecipeLines
            .AsNoTracking()
            .Include(l => l.InventoryItem).ThenInclude(i => i.BaseUnit)
            .Where(l => l.MenuItemId == menuItemId)
            .ToListAsync(ct);

        var costs = await LoadItemCostsAsync(lines.Select(l => l.InventoryItemId), ct);
        return Map(item, lines, costs, _currentUser.HasPermission(Permissions.InventoryMarginView));
    }

    private Task<Dictionary<Guid, decimal>> LoadItemCostsAsync(
        IEnumerable<Guid> itemIds,
        CancellationToken ct)
        => IngredientCosts.LoadAsync(_db, itemIds, ct);

    private static MenuItemRecipeDto Map(
        MenuItem item,
        IReadOnlyCollection<MenuItemRecipeLine> lines,
        IReadOnlyDictionary<Guid, decimal> costs,
        bool canViewMargin)
    {
        var mapped = lines
            .OrderBy(l => l.InventoryItem?.Name)
            .Select(l =>
            {
                var unitCost = costs.GetValueOrDefault(l.InventoryItemId);
                return new RecipeLineDto
                {
                    InventoryItemId = l.InventoryItemId,
                    ItemName = l.InventoryItem?.Name ?? string.Empty,
                    ItemNameAm = l.InventoryItem?.NameAm,
                    Sku = l.InventoryItem?.Sku,
                    BaseUnitCode = l.InventoryItem?.BaseUnit?.Code ?? string.Empty,
                    QuantityInBase = l.QuantityInBase,
                    UnitCost = unitCost,
                    LineCost = Math.Round(l.QuantityInBase * unitCost, 2)
                };
            })
            .ToList();

        var hasRecipe = mapped.Count > 0;
        var rawCost = hasRecipe ? mapped.Sum(l => l.QuantityInBase * l.UnitCost) : 0m;
        decimal? profit = null;
        decimal? marginPercent = null;
        if (canViewMargin && hasRecipe)
        {
            profit = Math.Round(item.UnitPrice - rawCost, 2);
            marginPercent = item.UnitPrice > 0 ? Math.Round(profit.Value / item.UnitPrice * 100m, 1) : 0m;
        }

        return new MenuItemRecipeDto
        {
            MenuItemId = item.Id,
            MenuItemName = item.Name,
            MenuItemNameAm = item.NameAm,
            CategoryName = item.Category?.Name ?? string.Empty,
            MenuItemPrice = item.UnitPrice,
            HasRecipe = hasRecipe,
            LineCount = mapped.Count,
            EstimatedCost = Math.Round(rawCost, 2),
            ProfitPerItem = profit,
            MarginPercent = marginPercent,
            Lines = mapped
        };
    }
}

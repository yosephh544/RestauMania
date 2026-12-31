using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Inventory;

namespace RestaurantManagement.Implementation.Services.Inventory;

public class InventoryStoreService : IInventoryStoreService
{
    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public InventoryStoreService(RestaurantDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<InventoryStoreSetupDto> GetAsync(CancellationToken ct = default)
    {
        // Everyone else sees only the stores and branches they work with.
        var ownBranches = CanManageStores ? null : await OwnBranchIdsAsync(ct);

        var stores = await _db.InventoryLocations
            .AsNoTracking()
            .Where(l => ownBranches == null || l.AllBranches || l.Branches.Any(b => ownBranches.Contains(b.BranchId)))
            .OrderBy(l => l.SortOrder)
            .ThenBy(l => l.Name)
            .Select(l => new InventoryStoreDto
            {
                Id = l.Id,
                Name = l.Name,
                AllBranches = l.AllBranches,
                BranchIds = l.Branches.Select(b => b.BranchId).ToList(),
                IsActive = l.IsActive,
                ItemsInStock = l.Balances.Count(b => b.Quantity != 0m),
                StockValue = l.Balances.Sum(b => b.Quantity * b.AverageCost)
            })
            .ToListAsync(ct);

        var branches = await _db.Branches
            .AsNoTracking()
            .Where(b => b.IsActive && (ownBranches == null || ownBranches.Contains(b.Id)))
            .OrderByDescending(b => b.Code == MainBranch.Code)
            .ThenBy(b => b.Name)
            .Select(b => new { b.Id, b.Name })
            .ToListAsync(ct);
        var branchIds = branches.Select(b => b.Id).ToList();
        var choices = await _db.RestaurantSettings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => branchIds.Contains(s.BranchId))
            .Select(s => new { s.BranchId, s.InventoryOrderStoreId, s.InventoryPurchaseStoreId })
            .ToDictionaryAsync(s => s.BranchId, ct);

        return new InventoryStoreSetupDto
        {
            CanEdit = CanManageStores,
            Stores = stores,
            Branches = branches.Select(b =>
            {
                var available = stores.Where(s => s.IsActive && (s.AllBranches || s.BranchIds.Contains(b.Id))).ToList();
                var choice = choices.GetValueOrDefault(b.Id);
                return new BranchStoresDto
                {
                    BranchId = b.Id,
                    BranchName = b.Name,
                    OrderStoreId = BranchStores.Choose(available, s => s.Id, choice?.InventoryOrderStoreId)?.Id,
                    PurchaseStoreId = BranchStores.Choose(available, s => s.Id, choice?.InventoryPurchaseStoreId)?.Id
                };
            }).ToList()
        };
    }

    public async Task<InventoryStoreSetupDto> CreateAsync(SaveInventoryStoreRequest request, CancellationToken ct = default)
    {
        EnsureCanManageStores();
        var name = await RequireUniqueNameAsync(request.Name, null, ct);
        var branchIds = await ResolveBranchesAsync(request, [], ct);

        await BranchStores.AddAsync(_db, _db.TenantRestaurantId, name, request.AllBranches, branchIds, ct);
        await _db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    public async Task<InventoryStoreSetupDto> UpdateAsync(
        Guid id, SaveInventoryStoreRequest request, CancellationToken ct = default)
    {
        EnsureCanManageStores();
        var store = await _db.InventoryLocations
            .Include(l => l.Branches)
            .FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("InventoryLocation", id);

        var name = await RequireUniqueNameAsync(request.Name, id, ct);
        var branchIds = await ResolveBranchesAsync(request, store.Branches.Select(b => b.BranchId).ToList(), ct);

        if (store.IsActive && !request.IsActive
            && await _db.InventoryBalances.AnyAsync(b => b.LocationId == id && b.Quantity != 0m, ct))
        {
            throw new ConflictException($"{store.Name} still holds stock. Transfer it to another store before switching this one off.");
        }

        await EnsureNotInUseAsync(store, request, branchIds, ct);

        store.Name = name;
        store.IsActive = request.IsActive;
        store.AllBranches = request.AllBranches;
        foreach (var link in store.Branches.Where(b => !branchIds.Contains(b.BranchId)).ToList())
            _db.InventoryLocationBranches.Remove(link);
        foreach (var branchId in branchIds.Where(b => store.Branches.All(l => l.BranchId != b)))
            _db.InventoryLocationBranches.Add(new InventoryLocationBranch { LocationId = id, BranchId = branchId });

        await _db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    public async Task<InventoryStoreSetupDto> SetBranchStoresAsync(
        Guid branchId, SetBranchStoresRequest request, CancellationToken ct = default)
    {
        EnsureCanManageStores();
        var branch = await _db.Branches
            .AsNoTracking()
            .Where(b => b.Id == branchId && b.IsActive)
            .Select(b => new BranchTarget(b.Id, b.Name, b.Restaurant.Name))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Branch", branchId);

        var chosen = new[] { request.OrderStoreId, request.PurchaseStoreId }.Distinct().ToList();
        var usable = await _db.InventoryLocations.CountAsync(l =>
            chosen.Contains(l.Id) && l.IsActive && (l.AllBranches || l.Branches.Any(b => b.BranchId == branchId)), ct);
        if (usable != chosen.Count)
            throw new ValidationException("Store", $"Choose stores that {branch.Name} uses.");

        var settings = (await BranchTargets.LoadSettingsAsync(_db, [branch], ct)).Single();
        settings.InventoryOrderStoreId = request.OrderStoreId;
        settings.InventoryPurchaseStoreId = request.PurchaseStoreId;
        settings.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    /// <summary>A branch must not silently start taking ingredients from a different store.</summary>
    private async Task EnsureNotInUseAsync(
        InventoryLocation store, SaveInventoryStoreRequest request, List<Guid> branchIds, CancellationToken ct)
    {
        var affected = (await GetAsync(ct)).Branches
            .Where(b => b.OrderStoreId == store.Id || b.PurchaseStoreId == store.Id)
            .Where(b => !request.IsActive || (!request.AllBranches && !branchIds.Contains(b.BranchId)))
            .Select(b => b.BranchName)
            .ToList();
        if (affected.Count == 0)
            return;

        throw new ConflictException(
            $"{string.Join(", ", affected)} uses {store.Name} for orders or purchases. Choose another store for that branch first.");
    }

    private async Task<string> RequireUniqueNameAsync(string value, Guid? exceptId, CancellationToken ct)
    {
        var name = (value ?? string.Empty).Trim();
        if (name.Length < 2)
            throw new ValidationException("Name", "Enter a store name of at least 2 characters.");
        if (await _db.InventoryLocations.AnyAsync(l => l.Name == name && l.Id != exceptId, ct))
            throw new ConflictException($"A store named {name} already exists.");
        return name;
    }

    private async Task<List<Guid>> ResolveBranchesAsync(
        SaveInventoryStoreRequest request, IReadOnlyCollection<Guid> linked, CancellationToken ct)
    {
        if (request.AllBranches)
            return [];

        var chosen = (request.BranchIds ?? []).Distinct().ToList();
        if (chosen.Count == 0)
            throw new ValidationException("BranchIds", "Choose at least one branch for this store.");

        // A branch that was switched off later may keep its link.
        var valid = await _db.Branches
            .CountAsync(b => chosen.Contains(b.Id) && (b.IsActive || linked.Contains(b.Id)), ct);
        if (valid != chosen.Count)
            throw new ValidationException("BranchIds", "A chosen branch does not exist or is switched off. Reload the page.");
        return chosen;
    }

    private bool CanManageStores => _currentUser.HasPermission(Permissions.SettingsInventoryManage);

    /// <summary>The branch being worked in, plus every branch a manager is assigned to.</summary>
    private async Task<List<Guid>> OwnBranchIdsAsync(CancellationToken ct)
    {
        var userId = _currentUser.UserId;
        var ids = await _db.UserBranches
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .Select(b => b.BranchId)
            .ToListAsync(ct);
        ids.Add(_db.TenantBranchId);
        return ids;
    }

    /// <summary>Stores reach across branches, so setting them up needs the store setup permission.</summary>
    private void EnsureCanManageStores()
    {
        if (!CanManageStores)
            throw new ForbiddenException("You do not have permission to set up stores.");
    }
}

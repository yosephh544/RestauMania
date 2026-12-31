using System.Data;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Pagination;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Common.Extensions;

namespace RestaurantManagement.Implementation.Services.Inventory;

/// <summary>
/// Purchasing receipts and location-to-location transfers. Every balance change is
/// written together with an immutable stock movement in the same transaction.
/// </summary>
public class InventoryStockService : IInventoryStockService
{
    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDailyNumberService _numbers;

    public InventoryStockService(
        RestaurantDbContext db,
        ICurrentUserService currentUserService,
        IDailyNumberService numbers)
    {
        _db = db;
        _currentUserService = currentUserService;
        _numbers = numbers;
    }

    // ── Purchases ────────────────────────────────────────────────────────────

    public async Task<PurchaseReceiptDto> RecordPurchaseAsync(RecordPurchaseRequest request, CancellationToken ct = default)
    {
        if (request.Lines is null || request.Lines.Count == 0)
            throw new ValidationException("Lines", "Add at least one item to the purchase.");

        var location = await FindLocationAsync(request.LocationId, ct)
            ?? throw new NotFoundException("InventoryLocation", request.LocationId);

        var items = await LoadItemsAsync(request.Lines.Select(l => l.ItemId), ct);
        var prepared = PreparePurchaseLines(request.Lines, items);

        var receivedAt = request.ReceivedAt ?? DateTime.UtcNow;
        var now = DateTime.UtcNow;
        var reference = await _numbers.NextPurchaseNumberAsync(ct);

        var receipt = new PurchaseReceipt
        {
            Id = Guid.NewGuid(),
            Reference = reference,
            LocationId = location.Id,
            Location = location,
            ReceivedAt = receivedAt,
            Note = request.Note.TrimToNull(),
            CreatedByUserId = _currentUserService.UserId,
            CreatedAt = now
        };

        foreach (var line in prepared)
        {
            receipt.Lines.Add(new PurchaseReceiptLine
            {
                Id = Guid.NewGuid(),
                PurchaseReceiptId = receipt.Id,
                ItemId = line.Item.Id,
                Item = line.Item,
                UnitId = line.Unit.Id,
                Unit = line.Unit,
                Quantity = line.Quantity,
                FactorToBase = line.Factor,
                QuantityInBase = line.QuantityInBase,
                UnitCost = line.UnitCost,
                CostPerBaseUnit = line.CostPerBaseUnit,
                LineTotal = line.LineTotal
            });
        }

        receipt.TotalCost = Math.Round(prepared.Sum(l => l.LineTotal), 2);

        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
            : null;
        try
        {
            var balances = await LoadBalancesAsync(prepared.Select(l => l.Item.Id).ToList(), location.Id, ct);

            foreach (var line in prepared)
            {
                if (!balances.TryGetValue(line.Item.Id, out var balance))
                {
                    balance = new InventoryBalance
                    {
                        Id = Guid.NewGuid(),
                        ItemId = line.Item.Id,
                        LocationId = location.Id
                    };
                    _db.InventoryBalances.Add(balance);
                    balances[line.Item.Id] = balance;
                }

                var previousQuantity = balance.Quantity;
                var newQuantity = previousQuantity + line.QuantityInBase;
                balance.AverageCost = newQuantity == 0m
                    ? 0m
                    : Math.Round(
                        ((previousQuantity * balance.AverageCost) + (line.QuantityInBase * line.CostPerBaseUnit)) / newQuantity,
                        4);
                balance.Quantity = newQuantity;
                balance.UpdatedAt = now;

                _db.StockTransactions.Add(new StockTransaction
                {
                    Id = Guid.NewGuid(),
                    ItemId = line.Item.Id,
                    LocationId = location.Id,
                    Type = StockTransactionType.Purchase,
                    QuantityDelta = line.QuantityInBase,
                    UnitCost = line.CostPerBaseUnit,
                    ReferenceType = StockReferenceType.Purchase.ToString(),
                    ReferenceId = receipt.Id,
                    Note = receipt.Note,
                    CreatedByUserId = _currentUserService.UserId,
                    CreatedAt = now
                });
            }

            _db.PurchaseReceipts.Add(receipt);
            await _db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);

            return MapPurchase(receipt);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction is not null) await transaction.RollbackAsync(ct);
            throw new ConflictException("Stock changed while receiving the purchase. Reload and try again.");
        }
    }

    public async Task<PagedResponse<PurchaseReceiptDto>> GetPurchasesAsync(PurchasesQuery query, CancellationToken ct = default)
    {
        // A shared store shows what every branch delivered to it, so the stock on hand adds up.
        var (unscoped, branchId, storeIds) = await ScopeAsync(ct);
        var receipts = _db.PurchaseReceipts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => unscoped || r.BranchId == branchId || storeIds.Contains(r.LocationId))
            .Include(r => r.Location)
            .Include(r => r.Lines).ThenInclude(l => l.Item).ThenInclude(i => i.BaseUnit)
            .Include(r => r.Lines).ThenInclude(l => l.Unit)
            .AsQueryable();

        if (query.LocationId.HasValue)
            receipts = receipts.Where(r => r.LocationId == query.LocationId.Value);

        if (query.From.HasValue)
            receipts = receipts.Where(r => r.ReceivedAt >= query.From.Value.Date);

        if (query.To.HasValue)
        {
            var end = query.To.Value.Date.AddDays(1);
            receipts = receipts.Where(r => r.ReceivedAt < end);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            receipts = receipts.Where(r =>
                r.Reference.Contains(search) ||
                (r.Note != null && r.Note.Contains(search)) ||
                r.Lines.Any(l => l.Item.Name.Contains(search)));
        }

        var total = await receipts.CountAsync(ct);
        var rows = await receipts
            .OrderByDescending(r => r.ReceivedAt)
            .ThenByDescending(r => r.Reference)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var names = await BranchNamesAsync(rows.Select(r => r.BranchId), ct);
        return PagedResponse<PurchaseReceiptDto>.Ok(
            rows.Select(r => MapPurchase(r, names.GetValueOrDefault(r.BranchId))).ToList(),
            PaginationMeta.Create(query.Page, query.PageSize, total));
    }

    // ── Transfers ────────────────────────────────────────────────────────────

    public async Task<StockTransferDto> CreateTransferAsync(CreateTransferRequest request, CancellationToken ct = default)
    {
        if (request.FromLocationId == request.ToLocationId)
            throw new ValidationException("ToLocationId", "The destination must differ from the source location.");

        if (request.Lines is null || request.Lines.Count == 0)
            throw new ValidationException("Lines", "Add at least one item to the transfer.");

        var from = await FindLocationAsync(request.FromLocationId, ct)
            ?? throw new NotFoundException("InventoryLocation", request.FromLocationId);
        var to = await FindLocationAsync(request.ToLocationId, ct)
            ?? throw new NotFoundException("InventoryLocation", request.ToLocationId);

        var items = await LoadItemsAsync(request.Lines.Select(l => l.ItemId), ct);
        var prepared = PrepareTransferLines(request.Lines, items);

        var now = DateTime.UtcNow;
        var reference = await _numbers.NextTransferNumberAsync(ct);

        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
            : null;
        try
        {
            var itemIds = prepared.Select(l => l.Item.Id).Distinct().ToList();
            var fromBalances = await LoadBalancesAsync(itemIds, from.Id, ct);
            var toBalances = await LoadBalancesAsync(itemIds, to.Id, ct);

            EnsureSufficientStock(prepared, fromBalances, from);

            var transfer = new StockTransfer
            {
                Id = Guid.NewGuid(),
                Reference = reference,
                FromLocationId = from.Id,
                FromLocation = from,
                ToLocationId = to.Id,
                ToLocation = to,
                Note = request.Note.TrimToNull(),
                CreatedByUserId = _currentUserService.UserId,
                CreatedAt = now
            };

            decimal totalCost = 0m;

            foreach (var line in prepared)
            {
                var source = fromBalances[line.Item.Id];
                var costPerBase = source.AverageCost;
                var lineTotal = Math.Round(line.QuantityInBase * costPerBase, 2);
                totalCost += lineTotal;

                source.Quantity -= line.QuantityInBase;
                source.UpdatedAt = now;

                if (!toBalances.TryGetValue(line.Item.Id, out var destination))
                {
                    destination = new InventoryBalance
                    {
                        Id = Guid.NewGuid(),
                        ItemId = line.Item.Id,
                        LocationId = to.Id
                    };
                    _db.InventoryBalances.Add(destination);
                    toBalances[line.Item.Id] = destination;
                }

                destination.AverageCost = destination.Quantity + line.QuantityInBase == 0m
                    ? costPerBase
                    : Math.Round(
                        ((destination.Quantity * destination.AverageCost) + (line.QuantityInBase * costPerBase))
                        / (destination.Quantity + line.QuantityInBase),
                        4);
                destination.Quantity += line.QuantityInBase;
                destination.UpdatedAt = now;

                transfer.Lines.Add(new StockTransferLine
                {
                    Id = Guid.NewGuid(),
                    StockTransferId = transfer.Id,
                    ItemId = line.Item.Id,
                    Item = line.Item,
                    UnitId = line.Unit.Id,
                    Unit = line.Unit,
                    Quantity = line.Quantity,
                    FactorToBase = line.Factor,
                    QuantityInBase = line.QuantityInBase,
                    UnitCost = Math.Round(costPerBase * line.Factor, 4),
                    CostPerBaseUnit = costPerBase,
                    LineTotal = lineTotal
                });

                _db.StockTransactions.Add(new StockTransaction
                {
                    Id = Guid.NewGuid(),
                    ItemId = line.Item.Id,
                    LocationId = from.Id,
                    Type = StockTransactionType.TransferOut,
                    QuantityDelta = -line.QuantityInBase,
                    UnitCost = costPerBase,
                    ReferenceType = StockReferenceType.Transfer.ToString(),
                    ReferenceId = transfer.Id,
                    Note = transfer.Note,
                    CreatedByUserId = _currentUserService.UserId,
                    CreatedAt = now
                });

                _db.StockTransactions.Add(new StockTransaction
                {
                    Id = Guid.NewGuid(),
                    ItemId = line.Item.Id,
                    LocationId = to.Id,
                    Type = StockTransactionType.TransferIn,
                    QuantityDelta = line.QuantityInBase,
                    UnitCost = costPerBase,
                    ReferenceType = StockReferenceType.Transfer.ToString(),
                    ReferenceId = transfer.Id,
                    Note = transfer.Note,
                    CreatedByUserId = _currentUserService.UserId,
                    CreatedAt = now
                });
            }

            transfer.TotalCost = Math.Round(totalCost, 2);

            _db.StockTransfers.Add(transfer);
            await _db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);

            return MapTransfer(transfer);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (transaction is not null) await transaction.RollbackAsync(ct);
            throw new ConflictException("Stock changed while transferring. Reload and try again.");
        }
    }

    public async Task<PagedResponse<StockTransferDto>> GetTransfersAsync(TransfersQuery query, CancellationToken ct = default)
    {
        var (unscoped, branchId, storeIds) = await ScopeAsync(ct);
        var transfers = _db.StockTransfers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => unscoped || t.BranchId == branchId
                || storeIds.Contains(t.FromLocationId) || storeIds.Contains(t.ToLocationId))
            .Include(t => t.FromLocation)
            .Include(t => t.ToLocation)
            .Include(t => t.Lines).ThenInclude(l => l.Item).ThenInclude(i => i.BaseUnit)
            .Include(t => t.Lines).ThenInclude(l => l.Unit)
            .AsQueryable();

        if (query.FromLocationId.HasValue)
            transfers = transfers.Where(t => t.FromLocationId == query.FromLocationId.Value);

        if (query.ToLocationId.HasValue)
            transfers = transfers.Where(t => t.ToLocationId == query.ToLocationId.Value);

        if (query.From.HasValue)
            transfers = transfers.Where(t => t.CreatedAt >= query.From.Value.Date);

        if (query.To.HasValue)
        {
            var end = query.To.Value.Date.AddDays(1);
            transfers = transfers.Where(t => t.CreatedAt < end);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            transfers = transfers.Where(t =>
                t.Reference.Contains(search) ||
                (t.Note != null && t.Note.Contains(search)) ||
                t.Lines.Any(l => l.Item.Name.Contains(search)));
        }

        var total = await transfers.CountAsync(ct);
        var rows = await transfers
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Reference)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var names = await BranchNamesAsync(rows.Select(t => t.BranchId), ct);
        return PagedResponse<StockTransferDto>.Ok(
            rows.Select(t => MapTransfer(t, names.GetValueOrDefault(t.BranchId))).ToList(),
            PaginationMeta.Create(query.Page, query.PageSize, total));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private sealed record PreparedLine(
        InventoryItem Item,
        UnitOfMeasure Unit,
        decimal Factor,
        decimal Quantity,
        decimal QuantityInBase,
        decimal UnitCost,
        decimal CostPerBaseUnit,
        decimal LineTotal);

    private static List<PreparedLine> PreparePurchaseLines(
        IEnumerable<PurchaseLineInput> inputs,
        IReadOnlyDictionary<Guid, InventoryItem> items)
    {
        var result = new List<PreparedLine>();

        foreach (var input in inputs)
        {
            var (item, itemUnit) = ResolveLine(items, input.ItemId, input.UnitId, input.Quantity);

            if (input.UnitCost < 0)
                throw new ValidationException("Lines", $"The unit cost for '{item.Name}' cannot be negative.");

            var baseQuantity = ToBaseQuantity(item, itemUnit, input.Quantity);
            var costPerBase = Math.Round(input.UnitCost / itemUnit.FactorToBase, 4);

            result.Add(new PreparedLine(
                item,
                itemUnit.Unit!,
                itemUnit.FactorToBase,
                input.Quantity,
                baseQuantity,
                Math.Round(input.UnitCost, 4),
                costPerBase,
                Math.Round(input.Quantity * input.UnitCost, 2)));
        }

        return result;
    }

    private static List<PreparedLine> PrepareTransferLines(
        IEnumerable<TransferLineInput> inputs,
        IReadOnlyDictionary<Guid, InventoryItem> items)
    {
        var result = new List<PreparedLine>();

        foreach (var input in inputs)
        {
            var (item, itemUnit) = ResolveLine(items, input.ItemId, input.UnitId, input.Quantity);
            var baseQuantity = ToBaseQuantity(item, itemUnit, input.Quantity);

            result.Add(new PreparedLine(
                item,
                itemUnit.Unit!,
                itemUnit.FactorToBase,
                input.Quantity,
                baseQuantity,
                0m,
                0m,
                0m));
        }

        return result;
    }

    /// <summary>Validates the item, its unit and a positive quantity for a document line.</summary>
    private static (InventoryItem Item, InventoryItemUnit Unit) ResolveLine(
        IReadOnlyDictionary<Guid, InventoryItem> items,
        Guid itemId,
        Guid unitId,
        decimal quantity)
    {
        if (!items.TryGetValue(itemId, out var item))
            throw new ValidationException("Lines", "One of the selected items no longer exists.");

        var itemUnit = ResolveUnit(item, unitId);

        if (quantity <= 0)
            throw new ValidationException("Lines", $"The quantity for '{item.Name}' must be greater than zero.");

        return (item, itemUnit);
    }

    private static decimal ToBaseQuantity(InventoryItem item, InventoryItemUnit itemUnit, decimal quantity)
    {
        var baseQuantity = Math.Round(quantity * itemUnit.FactorToBase, 3);
        if (baseQuantity <= 0)
            throw new ValidationException("Lines", $"The converted quantity for '{item.Name}' must be greater than zero.");
        return baseQuantity;
    }

    private static InventoryItemUnit ResolveUnit(InventoryItem item, Guid unitId)
    {
        var itemUnit = item.Units.FirstOrDefault(u => u.UnitId == unitId)
            ?? throw new ValidationException("Lines", $"The selected unit is not configured for '{item.Name}'.");

        if (itemUnit.Unit is null)
            throw new ValidationException("Lines", $"The selected unit for '{item.Name}' is unavailable.");

        return itemUnit;
    }

    private static void EnsureSufficientStock(
        IReadOnlyCollection<PreparedLine> lines,
        IReadOnlyDictionary<Guid, InventoryBalance> balances,
        InventoryLocation location)
    {
        foreach (var group in lines.GroupBy(l => l.Item.Id))
        {
            var requested = group.Sum(l => l.QuantityInBase);
            var available = balances.TryGetValue(group.Key, out var balance) ? balance.Quantity : 0m;

            if (available < requested)
            {
                var item = group.First().Item;
                var unit = item.BaseUnit?.Code ?? string.Empty;
                throw new ValidationException(
                    "Lines",
                    $"Not enough {item.Name} at {location.Name}: available {available:0.###} {unit}, requested {requested:0.###} {unit}.");
            }
        }
    }

    private async Task<Dictionary<Guid, InventoryItem>> LoadItemsAsync(IEnumerable<Guid> itemIds, CancellationToken ct)
    {
        var ids = itemIds.Distinct().ToList();
        var items = await _db.InventoryItems
            .Include(i => i.BaseUnit)
            .Include(i => i.Units).ThenInclude(u => u.Unit)
            .Where(i => ids.Contains(i.Id))
            .ToListAsync(ct);

        if (items.Count != ids.Count)
            throw new ValidationException("Lines", "One of the selected items no longer exists.");

        return items.ToDictionary(i => i.Id);
    }

    private async Task<(bool Unscoped, Guid BranchId, List<Guid> StoreIds)> ScopeAsync(CancellationToken ct)
        => (_db.TenantFiltersDisabled, _db.TenantBranchId, await BranchStores.Available(_db).Select(l => l.Id).ToListAsync(ct));

    private async Task<Dictionary<Guid, string>> BranchNamesAsync(IEnumerable<Guid> branchIds, CancellationToken ct)
    {
        var ids = branchIds.Distinct().ToList();
        return await _db.Branches.AsNoTracking()
            .Where(b => ids.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.Name, ct);
    }

    private async Task<InventoryLocation?> FindLocationAsync(Guid id, CancellationToken ct)
        => await BranchStores.Available(_db).FirstOrDefaultAsync(l => l.Id == id, ct);

    private async Task<Dictionary<Guid, InventoryBalance>> LoadBalancesAsync(
        IReadOnlyCollection<Guid> itemIds,
        Guid locationId,
        CancellationToken ct)
        => await _db.InventoryBalances
            .Where(b => b.LocationId == locationId && itemIds.Contains(b.ItemId))
            .ToDictionaryAsync(b => b.ItemId, b => b, ct);


    private static PurchaseReceiptDto MapPurchase(PurchaseReceipt receipt, string? branchName = null) => new()
    {
        Id = receipt.Id,
        Reference = receipt.Reference,
        LocationId = receipt.LocationId,
        LocationName = receipt.Location?.Name ?? string.Empty,
        ReceivedAt = receipt.ReceivedAt,
        BranchName = branchName ?? string.Empty,
        Note = receipt.Note,
        TotalCost = receipt.TotalCost,
        CreatedByUserId = receipt.CreatedByUserId,
        CreatedAt = receipt.CreatedAt,
        Lines = receipt.Lines.Select(l => new PurchaseLineDto
        {
            ItemId = l.ItemId,
            ItemName = l.Item?.Name ?? string.Empty,
            Sku = l.Item?.Sku,
            UnitId = l.UnitId,
            UnitCode = l.Unit?.Code ?? string.Empty,
            Quantity = l.Quantity,
            FactorToBase = l.FactorToBase,
            QuantityInBase = l.QuantityInBase,
            BaseUnitCode = l.Item?.BaseUnit?.Code ?? string.Empty,
            UnitCost = l.UnitCost,
            CostPerBaseUnit = l.CostPerBaseUnit,
            LineTotal = l.LineTotal
        }).ToList()
    };

    private static StockTransferDto MapTransfer(StockTransfer transfer, string? branchName = null) => new()
    {
        Id = transfer.Id,
        Reference = transfer.Reference,
        FromLocationId = transfer.FromLocationId,
        FromLocationName = transfer.FromLocation?.Name ?? string.Empty,
        ToLocationId = transfer.ToLocationId,
        ToLocationName = transfer.ToLocation?.Name ?? string.Empty,
        BranchName = branchName ?? string.Empty,
        Note = transfer.Note,
        TotalCost = transfer.TotalCost,
        CreatedByUserId = transfer.CreatedByUserId,
        CreatedAt = transfer.CreatedAt,
        Lines = transfer.Lines.Select(l => new TransferLineDto
        {
            ItemId = l.ItemId,
            ItemName = l.Item?.Name ?? string.Empty,
            Sku = l.Item?.Sku,
            UnitId = l.UnitId,
            UnitCode = l.Unit?.Code ?? string.Empty,
            Quantity = l.Quantity,
            FactorToBase = l.FactorToBase,
            QuantityInBase = l.QuantityInBase,
            BaseUnitCode = l.Item?.BaseUnit?.Code ?? string.Empty,
            UnitCost = l.UnitCost,
            LineTotal = l.LineTotal
        }).ToList()
    };
}

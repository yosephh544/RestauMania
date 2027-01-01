using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Extensions;
using RestaurantManagement.Infrustructure.Common.Pagination;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Inventory;

namespace RestaurantManagement.Implementation.Services.Inventory;

/// <summary>
/// Manual stock changes: waste (spoiled, damaged, lost), counts and corrections.
/// A change within the restaurant's approval threshold is posted at once;
/// above it, or when the stock has no cost to compare, it waits as Pending unless the person recording it may approve.
/// Posted changes move the balance and write an immutable stock movement in the same
/// transaction. Rejected corrections leave stock untouched.
/// </summary>
public class InventoryAdjustmentService : IInventoryAdjustmentService
{
    private static readonly string AdjustmentReference = StockReferenceType.StockAdjustment.ToString();

    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUserService;

    public InventoryAdjustmentService(RestaurantDbContext db, ICurrentUserService currentUserService)
    {
        _db = db;
        _currentUserService = currentUserService;
    }

    public async Task<StockAdjustmentDto> RecordWasteAsync(RecordWasteRequest request, CancellationToken ct = default)
    {
        if (request.Quantity <= 0)
            throw new ValidationException("Quantity", "The quantity must be greater than zero.");

        var location = await FindLocationAsync(request.LocationId, ct)
            ?? throw new NotFoundException("InventoryLocation", request.LocationId);
        var item = await LoadItemAsync(request.ItemId, ct);
        var baseQuantity = ToBaseQuantity(item, request.UnitId, request.Quantity);

        return await ChangeByAsync(location, StockAdjustmentKind.Waste, request.Note, item, -baseQuantity, ct);
    }

    public async Task<StockAdjustmentDto> RecordCountCorrectionAsync(
        RecordCountCorrectionRequest request, CancellationToken ct = default)
        => (await RecordStockCountAsync(new RecordStockCountRequest
        {
            LocationId = request.LocationId,
            Note = request.Note,
            Lines = [new() { ItemId = request.ItemId, UnitId = request.UnitId, CountedQuantity = request.CountedQuantity }]
        }, ct)).Single();

    public async Task<List<StockAdjustmentDto>> RecordStockCountAsync(
        RecordStockCountRequest request, CancellationToken ct = default)
    {
        if (request.Lines.Count == 0)
            throw new ValidationException("Lines", "Enter at least one counted quantity.");
        if (request.Lines.Any(l => l.CountedQuantity < 0))
            throw new ValidationException("CountedQuantity", "The counted quantity cannot be negative.");
        if (request.Lines.Select(l => l.ItemId).Distinct().Count() != request.Lines.Count)
            throw new ValidationException("Lines", "Each item can be counted only once.");

        var location = await FindLocationAsync(request.LocationId, ct)
            ?? throw new NotFoundException("InventoryLocation", request.LocationId);

        var itemIds = request.Lines.Select(l => l.ItemId).ToList();
        var items = await _db.InventoryItems
            .Include(i => i.BaseUnit)
            .Include(i => i.Units)
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, ct);

        var counted = request.Lines
            .Select(line =>
            {
                var item = items.GetValueOrDefault(line.ItemId)
                    ?? throw new NotFoundException("InventoryItem", line.ItemId);
                return (Item: item, Base: ConvertToBase(item, line.UnitId, line.CountedQuantity));
            })
            .ToList();

        return await PostOrHoldAsync(
            location,
            StockAdjustmentKind.CountCorrection,
            request.Note,
            counted.Select(c => c.Item).ToList(),
            (item, onHand) => counted.First(c => c.Item.Id == item.Id).Base - onHand,
            "The counted quantity matches the current balance.",
            ct);
    }

    public async Task<StockAdjustmentDto> RecordCorrectionAsync(
        RecordCorrectionRequest request, CancellationToken ct = default)
    {
        if (request.QuantityChange == 0)
            throw new ValidationException("QuantityChange", "Enter the quantity to add or remove.");
        if (request.Note.TrimToNull() is null)
            throw new ValidationException("Note", "Say why the stock is being corrected.");

        var location = await FindLocationAsync(request.LocationId, ct)
            ?? throw new NotFoundException("InventoryLocation", request.LocationId);
        var item = await LoadItemAsync(request.ItemId, ct);
        var change = Math.Sign(request.QuantityChange)
            * ToBaseQuantity(item, request.UnitId, Math.Abs(request.QuantityChange));

        return await ChangeByAsync(location, StockAdjustmentKind.Correction, request.Note, item, change, ct);
    }

    /// <summary>Adds or removes a known quantity; never more than the store has.</summary>
    private async Task<StockAdjustmentDto> ChangeByAsync(
        InventoryLocation location, StockAdjustmentKind kind, string? note,
        InventoryItem item, decimal change, CancellationToken ct)
        => (await PostOrHoldAsync(
            location,
            kind,
            note,
            [item],
            (_, onHand) => change < 0 && onHand + change < 0
                ? throw NotEnough(item, location, onHand, -change)
                : change,
            "Enter the quantity to add or remove.",
            ct)).Single();

    /// <summary>
    /// Stores one adjustment per item whose stock would change, all or nothing. Each is posted
    /// at once when it is within the threshold or the actor may approve, and held otherwise.
    /// </summary>
    private async Task<List<StockAdjustmentDto>> PostOrHoldAsync(
        InventoryLocation location,
        StockAdjustmentKind kind,
        string? note,
        List<InventoryItem> items,
        Func<InventoryItem, decimal, decimal> changeFor,
        string nothingChanged,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var actorId = _currentUserService.UserId;
        var actorCanApprove = _currentUserService.HasPermission(Permissions.InventoryApprove);
        var settings = await _db.RestaurantSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var threshold = settings?.InventoryAdjustmentApprovalThreshold ?? 0m;
        var itemIds = items.Select(i => i.Id).ToList();

        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
            : null;
        try
        {
            var balances = await _db.InventoryBalances
                .Where(b => b.LocationId == location.Id && itemIds.Contains(b.ItemId))
                .ToDictionaryAsync(b => b.ItemId, ct);
            var adjustments = new List<StockAdjustment>();

            foreach (var item in items)
            {
                var balance = balances.GetValueOrDefault(item.Id);
                var delta = changeFor(item, balance?.Quantity ?? 0m);
                if (delta == 0m)
                    continue;

                var unitCost = balance?.AverageCost ?? 0m;
                var value = Math.Round(Math.Abs(delta) * unitCost, 2);

                // Stock without a cost has no value to compare, so it cannot slip under the threshold.
                var needsApproval = threshold <= 0m || unitCost <= 0m || value > threshold;

                var adjustment = new StockAdjustment
                {
                    Id = Guid.NewGuid(),
                    LocationId = location.Id,
                    Location = location,
                    ItemId = item.Id,
                    Item = item,
                    Kind = kind,
                    QuantityDelta = delta,
                    UnitCost = unitCost,
                    Value = value,
                    Note = note.TrimToNull(),
                    Status = needsApproval && !actorCanApprove ? StockAdjustmentStatus.Pending : StockAdjustmentStatus.Posted,
                    CreatedByUserId = actorId,
                    CreatedAt = now
                };

                if (adjustment.Status == StockAdjustmentStatus.Posted)
                {
                    balance ??= AddBalance(item.Id, location.Id);
                    adjustment.DecidedByUserId = actorId;
                    adjustment.DecidedAt = now;
                    ApplyToBalance(balance, adjustment, now);
                    _db.StockTransactions.Add(Movement(adjustment, now));
                }

                _db.StockAdjustments.Add(adjustment);
                adjustments.Add(adjustment);
            }

            if (adjustments.Count == 0)
                throw new ValidationException("CountedQuantity", nothingChanged);

            await _db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);

            var names = await UserNamesAsync(adjustments, ct);
            return adjustments.Select(a => Map(a, names)).ToList();
        }
        catch (Exception ex) when (LostToAnotherChange(ex))
        {
            throw new ConflictException("Stock changed while you were saving. Reload and try again.");
        }
    }

    public async Task<PagedResponse<StockAdjustmentDto>> GetAdjustmentsAsync(
        StockAdjustmentsQuery query, CancellationToken ct = default)
    {
        // A shared store shows adjustments made for it from every branch using it.
        var (unscoped, branchId, storeIds) = await ScopeAsync(ct);
        var adjustments = _db.StockAdjustments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => unscoped || a.BranchId == branchId || storeIds.Contains(a.LocationId))
            .Include(a => a.Location)
            .Include(a => a.Item).ThenInclude(i => i.BaseUnit)
            .AsQueryable();

        if (query.LocationId.HasValue)
            adjustments = adjustments.Where(a => a.LocationId == query.LocationId.Value);

        if (query.PendingOnly)
            adjustments = adjustments.Where(a => a.Status == StockAdjustmentStatus.Pending);

        var total = await adjustments.CountAsync(ct);
        var rows = await adjustments
            .OrderBy(a => a.Status == StockAdjustmentStatus.Pending ? 0 : 1)
            .ThenByDescending(a => a.CreatedAt)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var names = await UserNamesAsync(rows, ct);
        return PagedResponse<StockAdjustmentDto>.Ok(
            rows.Select(a => Map(a, names)).ToList(),
            PaginationMeta.Create(query.Page, query.PageSize, total));
    }

    public async Task<StockAdjustmentDto> ApproveAsync(Guid id, CancellationToken ct = default)
    {
        var adjustment = await LoadAsync(id, ct);
        if (adjustment.Status != StockAdjustmentStatus.Pending)
            throw new ConflictException("This adjustment has already been decided.");

        var location = await FindLocationAsync(adjustment.LocationId, ct)
            ?? throw new NotFoundException("InventoryLocation", adjustment.LocationId);

        var actorId = _currentUserService.RequireUserId();
        var now = DateTime.UtcNow;

        await using var transaction = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct)
            : null;
        try
        {
            var balance = await _db.InventoryBalances
                .FirstOrDefaultAsync(b => b.ItemId == adjustment.ItemId && b.LocationId == adjustment.LocationId, ct);
            var current = balance?.Quantity ?? 0m;
            if (adjustment.QuantityDelta < 0m && current + adjustment.QuantityDelta < 0m)
            {
                var unit = adjustment.Item.BaseUnit?.Code ?? string.Empty;
                throw new ValidationException(
                    "Quantity",
                    $"Not enough {adjustment.Item.Name} at {location.Name}: on hand {current:0.###} {unit}, the correction removes {-adjustment.QuantityDelta:0.###} {unit}. Reject it or recount first.");
            }

            balance ??= AddBalance(adjustment.ItemId, adjustment.LocationId);

            adjustment.Status = StockAdjustmentStatus.Posted;
            adjustment.DecidedByUserId = actorId;
            adjustment.DecidedAt = now;

            ApplyToBalance(balance, adjustment, now);
            _db.StockTransactions.Add(Movement(adjustment, now));

            await _db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);

            return await MapAsync(adjustment, ct);
        }
        catch (Exception ex) when (LostToAnotherChange(ex))
        {
            throw new ConflictException("This adjustment or its stock changed while you were approving it. Reload and try again.");
        }
    }

    public async Task<StockAdjustmentDto> RejectAsync(Guid id, CancellationToken ct = default)
    {
        var adjustment = await LoadAsync(id, ct);
        if (adjustment.Status != StockAdjustmentStatus.Pending)
            throw new ConflictException("This adjustment has already been decided.");

        _ = await FindLocationAsync(adjustment.LocationId, ct)
            ?? throw new NotFoundException("InventoryLocation", adjustment.LocationId);

        adjustment.Status = StockAdjustmentStatus.Rejected;
        adjustment.DecidedByUserId = _currentUserService.RequireUserId();
        adjustment.DecidedAt = DateTime.UtcNow;

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This adjustment has already been decided.");
        }

        return await MapAsync(adjustment, ct);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static void ApplyToBalance(InventoryBalance balance, StockAdjustment adjustment, DateTime now)
    {
        // Manual changes never touch the moving-average cost; only quantity moves.
        balance.Quantity += adjustment.QuantityDelta;
        balance.UpdatedAt = now;
    }

    private static StockTransaction Movement(StockAdjustment adjustment, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        ItemId = adjustment.ItemId,
        LocationId = adjustment.LocationId,
        Type = adjustment.Kind switch
        {
            StockAdjustmentKind.Waste => StockTransactionType.Waste,
            StockAdjustmentKind.Correction => StockTransactionType.Adjustment,
            _ => StockTransactionType.CountCorrection
        },
        QuantityDelta = adjustment.QuantityDelta,
        UnitCost = adjustment.UnitCost,
        ReferenceType = AdjustmentReference,
        ReferenceId = adjustment.Id,
        Note = adjustment.Note,
        CreatedByUserId = adjustment.DecidedByUserId ?? adjustment.CreatedByUserId,
        CreatedAt = now
    };

    // Two people changing the same stock at once: the row moved on, or SQL Server broke the
    // tie by ending one of the transactions (1205), which also rolled it back.
    private static bool LostToAnotherChange(Exception ex)
        => ex is DbUpdateConcurrencyException
            || ex.GetBaseException() is SqlException { Number: 1205 };

    private InventoryBalance AddBalance(Guid itemId, Guid locationId)
    {
        var balance = new InventoryBalance { Id = Guid.NewGuid(), ItemId = itemId, LocationId = locationId };
        _db.InventoryBalances.Add(balance);
        return balance;
    }

    private static ValidationException NotEnough(
        InventoryItem item, InventoryLocation location, decimal available, decimal requested)
    {
        var unit = item.BaseUnit?.Code ?? string.Empty;
        return new ValidationException(
            "Quantity",
            $"Not enough {item.Name} at {location.Name}: available {available:0.###} {unit}, requested {requested:0.###} {unit}.");
    }

    private static decimal ConvertToBase(InventoryItem item, Guid unitId, decimal quantity)
    {
        var itemUnit = item.Units.FirstOrDefault(u => u.UnitId == unitId)
            ?? throw new ValidationException("UnitId", "The selected unit is not configured for this item.");

        return Math.Round(quantity * itemUnit.FactorToBase, 3);
    }

    private static decimal ToBaseQuantity(InventoryItem item, Guid unitId, decimal quantity)
    {
        var baseQuantity = ConvertToBase(item, unitId, quantity);
        if (baseQuantity <= 0)
            throw new ValidationException("Quantity", "The converted quantity must be greater than zero.");

        return baseQuantity;
    }

    private async Task<InventoryItem> LoadItemAsync(Guid id, CancellationToken ct)
        => await _db.InventoryItems
               .Include(i => i.BaseUnit)
               .Include(i => i.Units)
               .FirstOrDefaultAsync(i => i.Id == id, ct)
           ?? throw new NotFoundException("InventoryItem", id);

    private async Task<StockAdjustment> LoadAsync(Guid id, CancellationToken ct)
        => await _db.StockAdjustments
               .IgnoreQueryFilters()
               .Include(a => a.Location)
               .Include(a => a.Item).ThenInclude(i => i.BaseUnit)
               .FirstOrDefaultAsync(a => a.Id == id, ct)
           ?? throw new NotFoundException("StockAdjustment", id);

    private async Task<InventoryLocation?> FindLocationAsync(Guid id, CancellationToken ct)
        => await BranchStores.Available(_db).FirstOrDefaultAsync(l => l.Id == id, ct);

    private async Task<(bool Unscoped, Guid BranchId, List<Guid> StoreIds)> ScopeAsync(CancellationToken ct)
        => (_db.TenantFiltersDisabled, _db.TenantBranchId, await BranchStores.Available(_db).Select(l => l.Id).ToListAsync(ct));

    private async Task<StockAdjustmentDto> MapAsync(StockAdjustment adjustment, CancellationToken ct)
    {
        var names = await UserNamesAsync([adjustment], ct);
        return Map(adjustment, names);
    }

    private async Task<Dictionary<Guid, string>> UserNamesAsync(
        IReadOnlyCollection<StockAdjustment> rows, CancellationToken ct)
    {
        var ids = rows
            .SelectMany(a => new[] { a.CreatedByUserId, a.DecidedByUserId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        if (ids.Count == 0)
            return [];

        return await _db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
    }

    private static StockAdjustmentDto Map(StockAdjustment adjustment, IReadOnlyDictionary<Guid, string> names) => new()
    {
        Id = adjustment.Id,
        LocationId = adjustment.LocationId,
        LocationName = adjustment.Location?.Name ?? string.Empty,
        ItemId = adjustment.ItemId,
        ItemName = adjustment.Item?.Name ?? string.Empty,
        BaseUnitCode = adjustment.Item?.BaseUnit?.Code ?? string.Empty,
        Kind = adjustment.Kind.ToWire(),
        Status = adjustment.Status.ToWire(),
        QuantityDelta = adjustment.QuantityDelta,
        UnitCost = adjustment.UnitCost,
        Value = adjustment.Value,
        Note = adjustment.Note,
        CreatedByUserId = adjustment.CreatedByUserId,
        CreatedByName = NameOf(names, adjustment.CreatedByUserId),
        CreatedAt = adjustment.CreatedAt,
        DecidedByUserId = adjustment.DecidedByUserId,
        DecidedByName = NameOf(names, adjustment.DecidedByUserId),
        DecidedAt = adjustment.DecidedAt
    };

    private static string? NameOf(IReadOnlyDictionary<Guid, string> names, Guid? userId)
        => userId.HasValue && names.TryGetValue(userId.Value, out var name) ? name : null;
}

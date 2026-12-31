using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Common;

namespace RestaurantManagement.Infrustructure.Models.Inventory;

/// <summary>
/// A manual stock change: waste (spoiled, damaged or lost) or a count correction.
/// Waste is posted immediately; a count correction whose value exceeds the restaurant's
/// approval threshold is stored as Pending until someone with the approval permission
/// accepts it. Only Posted rows have moved the balance and written a stock movement.
/// </summary>
public class StockAdjustment : BranchScopedEntity
{
    public Guid Id { get; set; }

    public Guid LocationId { get; set; }
    public InventoryLocation Location { get; set; } = default!;

    public Guid ItemId { get; set; }
    public InventoryItem Item { get; set; } = default!;

    public StockAdjustmentKind Kind { get; set; }

    /// <summary>Signed change in base units (negative removes stock).</summary>
    public decimal QuantityDelta { get; set; }

    /// <summary>Average cost per base unit when the adjustment was requested.</summary>
    public decimal UnitCost { get; set; }

    /// <summary>Value of the change: |QuantityDelta| x UnitCost, used for the approval threshold.</summary>
    public decimal Value { get; set; }

    public string? Note { get; set; }

    public StockAdjustmentStatus Status { get; set; } = StockAdjustmentStatus.Posted;

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Who posted or rejected it (the approver for pending count corrections).</summary>
    public Guid? DecidedByUserId { get; set; }
    public DateTime? DecidedAt { get; set; }
}

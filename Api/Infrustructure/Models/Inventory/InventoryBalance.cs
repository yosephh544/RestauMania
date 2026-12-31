using RestaurantManagement.Infrustructure.Models.Common;

namespace RestaurantManagement.Infrustructure.Models.Inventory;

/// <summary>
/// Current quantity and moving-average cost of one item at one location.
/// One row per item/location, shared by every branch that uses the location; updated only
/// inside stock posting transactions.
/// </summary>
public class InventoryBalance : RestaurantScopedEntity
{
    public Guid Id { get; set; }

    public Guid ItemId { get; set; }
    public InventoryItem Item { get; set; } = default!;

    public Guid LocationId { get; set; }
    public InventoryLocation Location { get; set; } = default!;

    /// <summary>Quantity in the item's base unit. May be negative in warn-only mode.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Weighted average cost per base unit, used for valuation and approval thresholds.</summary>
    public decimal AverageCost { get; set; }

    /// <summary>Optimistic concurrency token; balances are never edited without it.</summary>
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

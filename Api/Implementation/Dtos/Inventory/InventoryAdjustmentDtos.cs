using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Infrustructure.Common.Requests;

namespace RestaurantManagement.Implementation.Dtos.Inventory;

public class RecordWasteRequest
{
    public Guid LocationId { get; set; }
    public Guid ItemId { get; set; }

    /// <summary>Unit the quantity is expressed in; must be configured for the item.</summary>
    public Guid UnitId { get; set; }

    /// <summary>Quantity thrown away or lost (positive number; it is subtracted from stock).</summary>
    public decimal Quantity { get; set; }

    [MaxLength(300)]
    public string? Note { get; set; }
}

public class RecordCountCorrectionRequest
{
    public Guid LocationId { get; set; }
    public Guid ItemId { get; set; }

    /// <summary>Unit the counted quantity is expressed in; must be configured for the item.</summary>
    public Guid UnitId { get; set; }

    /// <summary>Quantity physically counted on hand. The change is counted minus current balance.</summary>
    public decimal CountedQuantity { get; set; }

    [MaxLength(300)]
    public string? Note { get; set; }
}

public class RecordCorrectionRequest
{
    public Guid LocationId { get; set; }
    public Guid ItemId { get; set; }

    /// <summary>Unit the change is expressed in; must be configured for the item.</summary>
    public Guid UnitId { get; set; }

    /// <summary>Signed change: positive adds stock, negative removes it.</summary>
    public decimal QuantityChange { get; set; }

    /// <summary>Why the stock is being corrected; required so an approver can judge it.</summary>
    [MaxLength(300)]
    public string? Note { get; set; }
}

public class RecordStockCountRequest
{
    public Guid LocationId { get; set; }

    [MaxLength(300)]
    public string? Note { get; set; }

    /// <summary>Only the items that were counted; anything left out is not changed.</summary>
    public List<StockCountLineInput> Lines { get; set; } = new();
}

public class StockCountLineInput
{
    public Guid ItemId { get; set; }
    public Guid UnitId { get; set; }
    public decimal CountedQuantity { get; set; }
}

public class StockAdjustmentsQuery : PagedRequest
{
    public Guid? LocationId { get; set; }

    /// <summary>Only adjustments still waiting for approval.</summary>
    public bool PendingOnly { get; set; }
}

public class StockAdjustmentDto
{
    public Guid Id { get; init; }
    public Guid LocationId { get; init; }
    public string LocationName { get; init; } = string.Empty;
    public Guid ItemId { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public string BaseUnitCode { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public decimal QuantityDelta { get; init; }
    public decimal UnitCost { get; init; }
    public decimal Value { get; init; }
    public string? Note { get; init; }
    public Guid? CreatedByUserId { get; init; }
    public string? CreatedByName { get; init; }
    public DateTime CreatedAt { get; init; }
    public Guid? DecidedByUserId { get; init; }
    public string? DecidedByName { get; init; }
    public DateTime? DecidedAt { get; init; }
}

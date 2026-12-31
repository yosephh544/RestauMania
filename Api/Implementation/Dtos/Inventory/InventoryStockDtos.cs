namespace RestaurantManagement.Implementation.Dtos.Inventory;

public class InventoryBalanceDto{
    public Guid ItemId { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public string? ItemNameAm { get; init; }
    public string? Sku { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public Guid LocationId { get; init; }
    public string LocationName { get; init; } = string.Empty;
    public string BaseUnitCode { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal AverageCost { get; init; }
    public decimal StockValue { get; init; }
    public decimal MinQuantity { get; init; }
    public bool IsLow { get; init; }
    public bool IsActive { get; init; }
}

/// <summary>An active item at or below its minimum level in one store.</summary>
public class InventoryLowStockAlertDto
{
    public Guid LocationId { get; init; }
    public string LocationName { get; init; } = string.Empty;
    public Guid ItemId { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public string? ItemNameAm { get; init; }
    public string? Sku { get; init; }
    public string BaseUnitCode { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal MinQuantity { get; init; }
}

public class InventoryStockQuery
{
    public Guid LocationId { get; set; }

    public string? Search { get; set; }

    /// <summary>Only rows at or below the item's reorder point.</summary>
    public bool LowOnly { get; set; }

    public bool HideZero { get; set; }
}

public class OpeningStockRequest
{
    public Guid ItemId { get; set; }
    public Guid LocationId { get; set; }

    /// <summary>Unit the quantity is expressed in; must be configured for the item.</summary>
    public Guid UnitId { get; set; }

    public decimal Quantity { get; set; }

    /// <summary>Cost of one unit (not one base unit).</summary>
    public decimal UnitCost { get; set; }

    public string? Note { get; set; }
}

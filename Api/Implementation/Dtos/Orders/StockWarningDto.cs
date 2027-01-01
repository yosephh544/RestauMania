namespace RestaurantManagement.Implementation.Dtos.Orders;

/// <summary>An ingredient that ran short, or reached its minimum, because this ticket started.</summary>
public class StockWarningDto
{
    public string ItemName { get; init; } = string.Empty;
    public string? ItemNameAm { get; init; }
    public string StoreName { get; init; } = string.Empty;
    public string UnitCode { get; init; } = string.Empty;

    /// <summary>On hand just before the ticket started.</summary>
    public decimal Available { get; init; }
    public decimal Required { get; init; }
    public decimal MinQuantity { get; init; }

    /// <summary>True when there was not enough; false when stock only fell to its minimum level.</summary>
    public bool IsShort { get; init; }
}

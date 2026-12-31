namespace RestaurantManagement.Infrustructure.Enums.Inventory;

/// <summary>
/// Why stock was manually reduced or corrected. Waste (spoiled, damaged, lost) is
/// posted immediately; count corrections follow the approval threshold rule.
/// </summary>
public enum StockAdjustmentKind
{
    Waste = 1,
    CountCorrection = 2
}

namespace RestaurantManagement.Infrustructure.Enums.Inventory;

/// <summary>
/// Why stock was manually changed. Every kind follows the approval threshold rule.
/// </summary>
public enum StockAdjustmentKind
{
    Waste = 1,
    CountCorrection = 2,
    Correction = 3
}

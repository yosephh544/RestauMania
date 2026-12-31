namespace RestaurantManagement.Infrustructure.Enums.Inventory;

/// <summary>
/// Lifecycle of a stock adjustment. Posted rows have already moved the balance;
/// Pending rows wait for someone with the inventory approval permission.
/// </summary>
public enum StockAdjustmentStatus
{
    Pending = 1,
    Posted = 2,
    Rejected = 3
}

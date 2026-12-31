namespace RestaurantManagement.Infrustructure.Enums.Inventory;

/// <summary>
/// Document kinds that can create a stock movement. Persisted as text in
/// stock_transactions.ReferenceType and used for idempotency checks.
/// </summary>
public enum StockReferenceType
{
    OpeningStock = 1,
    Purchase = 2,
    Transfer = 3,
    OrderItem = 4,
    StockAdjustment = 5
}

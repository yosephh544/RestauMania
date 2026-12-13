namespace RestaurantManagement.Infrustructure.Enums.Orders;

/// <summary>Lifecycle of an order a customer placed from the public QR menu.</summary>
public enum CustomerOrderStatus
{
    /// <summary>Waiting for a staff member to confirm it.</summary>
    Pending = 0,

    /// <summary>A staff member confirmed it and it became a regular order.</summary>
    Accepted = 1,

    /// <summary>A staff member declined it; no order was created.</summary>
    Rejected = 2
}

namespace RestaurantManagement.Infrustructure.Enums.Orders;

/// <summary>Lifecycle of a table booking a customer requested from the public menu.</summary>
public enum TableBookingStatus
{
    /// <summary>Waiting for staff to confirm it.</summary>
    Pending = 0,

    /// <summary>Staff confirmed the table.</summary>
    Confirmed = 1,

    /// <summary>Staff declined the request.</summary>
    Declined = 2,

    /// <summary>A confirmed booking that was later cancelled (no-show, customer called, ...).</summary>
    Cancelled = 3
}

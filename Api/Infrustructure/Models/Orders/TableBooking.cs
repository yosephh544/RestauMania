using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Common;

namespace RestaurantManagement.Infrustructure.Models.Orders;

/// <summary>
/// A table booking a customer requested from the restaurant's public menu. Staff
/// confirm (optionally assigning a table) or decline it. Only restaurants whose
/// online services are enabled by the SuperAdmin can receive these.
/// </summary>
public class TableBooking : BranchScopedEntity
{
    public Guid Id { get; set; }

    /// <summary>Short code the customer can quote, e.g. BK-7KD4Q.</summary>
    public string Code { get; set; } = default!;

    public string CustomerName { get; set; } = default!;
    public string CustomerPhone { get; set; } = default!;
    public int PartySize { get; set; }

    /// <summary>Requested arrival time, in UTC.</summary>
    public DateTime ReservedFor { get; set; }

    public string? Notes { get; set; }

    public TableBookingStatus Status { get; set; } = TableBookingStatus.Pending;

    /// <summary>Table assigned by staff when confirming.</summary>
    public string? TableNumber { get; set; }

    /// <summary>Message to the customer: decline reason or a note with the confirmation.</summary>
    public string? StaffNote { get; set; }

    public Guid? HandledByUserId { get; set; }
    public DateTime? HandledAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

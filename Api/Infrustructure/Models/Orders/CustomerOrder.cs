using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Common;

namespace RestaurantManagement.Infrustructure.Models.Orders;

/// <summary>
/// An order a customer placed by scanning the restaurant's QR menu. It waits in the
/// branch's QR order inbox until a staff member accepts it, which turns it into a
/// regular <see cref="Order"/> owned by that staff member, or rejects it.
/// Only restaurants whose online services are enabled by the SuperAdmin can receive these.
/// </summary>
public class CustomerOrder : BranchScopedEntity
{
    public Guid Id { get; set; }

    /// <summary>Short code the customer can show to staff, e.g. QR-7KD4.</summary>
    public string Code { get; set; } = default!;

    public OrderType OrderType { get; set; } = OrderType.DineIn;

    /// <summary>Table the customer is sitting at, for dine-in orders.</summary>
    public string? TableNumber { get; set; }

    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? Notes { get; set; }

    public CustomerOrderStatus Status { get; set; } = CustomerOrderStatus.Pending;

    /// <summary>Menu-price total shown to the customer; the accepted order recomputes tax and fees.</summary>
    public decimal EstimatedTotal { get; set; }

    public string? RejectionReason { get; set; }

    /// <summary>The regular order created when staff accepted this request.</summary>
    public Guid? OrderId { get; set; }
    public Guid? HandledByUserId { get; set; }
    public DateTime? HandledAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<CustomerOrderItem> Items { get; set; } = new List<CustomerOrderItem>();
}

/// <summary>One menu line of a customer QR order. Name and price are snapshotted for display.</summary>
public class CustomerOrderItem : BranchScopedEntity
{
    public Guid Id { get; set; }
    public Guid CustomerOrderId { get; set; }
    public Guid MenuItemId { get; set; }
    public string MenuItemName { get; set; } = default!;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public string? Notes { get; set; }

    public CustomerOrder CustomerOrder { get; set; } = default!;
}

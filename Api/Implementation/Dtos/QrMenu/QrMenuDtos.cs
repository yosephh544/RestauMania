using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Implementation.Dtos.Menu;

namespace RestaurantManagement.Implementation.Dtos.QrMenu;

/// <summary>Customer-facing menu served at the restaurant's public QR menu link.</summary>
public class QrMenuResponse
{
    public string RestaurantName { get; init; } = default!;
    public string Slug { get; init; } = default!;
    public string? Description { get; init; }
    public string? LogoUrl { get; init; }
    public string? CoverImageUrl { get; init; }

    /// <summary>True when the SuperAdmin enabled online services (ordering and booking); otherwise the menu is view-only.</summary>
    public bool OnlineServicesEnabled { get; init; }

    public List<QrMenuBranchResponse> Branches { get; init; } = new();
    public List<PublicMenuCategoryResponse> Categories { get; init; } = new();
}

public class QrMenuBranchResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = default!;
    public string Code { get; init; } = default!;
    public string? Address { get; init; }
    public decimal TakeawayFee { get; init; }
}

/// <summary>Order a customer submits from the public QR menu.</summary>
public class PlaceCustomerOrderRequest
{
    /// <summary>Branch to send the order to. Optional when the restaurant has a single active branch.</summary>
    public Guid? BranchId { get; set; }

    /// <summary>Branch code from the QR link, used when BranchId is not given.</summary>
    [MaxLength(20)]
    public string? BranchCode { get; set; }

    /// <summary>DINE_IN (default) or TAKEAWAY.</summary>
    public string? OrderType { get; set; }

    [MaxLength(20, ErrorMessage = "Table number cannot exceed 20 characters.")]
    public string? TableNumber { get; set; }

    [MaxLength(80, ErrorMessage = "Name cannot exceed 80 characters.")]
    public string? CustomerName { get; set; }

    [MaxLength(30, ErrorMessage = "Phone cannot exceed 30 characters.")]
    public string? CustomerPhone { get; set; }

    [MaxLength(500, ErrorMessage = "Notes cannot exceed 500 characters.")]
    public string? Notes { get; set; }

    [Required(ErrorMessage = "Order must contain at least one item.")]
    [MinLength(1, ErrorMessage = "Order must contain at least one item.")]
    [MaxLength(50, ErrorMessage = "An order can contain at most 50 lines.")]
    public List<PlaceCustomerOrderItem> Items { get; set; } = new();
}

public class PlaceCustomerOrderItem
{
    [Required]
    public Guid MenuItemId { get; set; }

    [Range(1, 50, ErrorMessage = "Quantity must be between 1 and 50.")]
    public int Quantity { get; set; }

    [MaxLength(200, ErrorMessage = "Item notes cannot exceed 200 characters.")]
    public string? Notes { get; set; }
}

public class CustomerOrderResponse
{
    public Guid Id { get; init; }
    public string Code { get; init; } = default!;
    public string Status { get; init; } = default!;
    public string OrderType { get; init; } = default!;
    public string? TableNumber { get; init; }
    public string? CustomerName { get; init; }
    public string? CustomerPhone { get; init; }
    public string? Notes { get; init; }
    public decimal EstimatedTotal { get; init; }
    public string? RejectionReason { get; init; }
    public Guid? OrderId { get; init; }
    public Guid BranchId { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? HandledAt { get; init; }
    public List<CustomerOrderItemResponse> Items { get; init; } = new();
}

public class CustomerOrderItemResponse
{
    public Guid MenuItemId { get; init; }
    public string Name { get; init; } = default!;
    public decimal UnitPrice { get; init; }
    public int Quantity { get; init; }
    public string? Notes { get; init; }
}

public class RejectCustomerOrderRequest
{
    [MaxLength(250, ErrorMessage = "Reason cannot exceed 250 characters.")]
    public string? Reason { get; set; }
}

/// <summary>Table booking a customer requests from the public menu.</summary>
public class RequestTableBookingRequest
{
    /// <summary>Branch to book at. Optional when the restaurant has a single active branch.</summary>
    public Guid? BranchId { get; set; }

    [MaxLength(20)]
    public string? BranchCode { get; set; }

    [Required(ErrorMessage = "Enter your name.")]
    [MaxLength(80, ErrorMessage = "Name cannot exceed 80 characters.")]
    public string CustomerName { get; set; } = default!;

    [Required(ErrorMessage = "Enter a phone number so the restaurant can reach you.")]
    [MaxLength(30, ErrorMessage = "Phone cannot exceed 30 characters.")]
    public string CustomerPhone { get; set; } = default!;

    [Range(1, 50, ErrorMessage = "Party size must be between 1 and 50.")]
    public int PartySize { get; set; }

    /// <summary>Requested arrival time. Send it with a UTC offset (ISO 8601).</summary>
    public DateTimeOffset ReservedFor { get; set; }

    [MaxLength(500, ErrorMessage = "Notes cannot exceed 500 characters.")]
    public string? Notes { get; set; }
}

public class TableBookingResponse
{
    public Guid Id { get; init; }
    public string Code { get; init; } = default!;
    public string Status { get; init; } = default!;
    public string CustomerName { get; init; } = default!;
    public string CustomerPhone { get; init; } = default!;
    public int PartySize { get; init; }
    public DateTime ReservedFor { get; init; }
    public string? Notes { get; init; }
    public string? TableNumber { get; init; }
    public string? StaffNote { get; init; }
    public Guid BranchId { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? HandledAt { get; init; }
}

/// <summary>Customer-safe view of a booking: no phone number.</summary>
public class PublicTableBookingResponse
{
    public Guid Id { get; init; }
    public string Code { get; init; } = default!;
    public string Status { get; init; } = default!;
    public int PartySize { get; init; }
    public DateTime ReservedFor { get; init; }
    public string? TableNumber { get; init; }
    public string? StaffNote { get; init; }
}

public class ConfirmTableBookingRequest
{
    [MaxLength(20, ErrorMessage = "Table number cannot exceed 20 characters.")]
    public string? TableNumber { get; set; }

    [MaxLength(250, ErrorMessage = "Note cannot exceed 250 characters.")]
    public string? Note { get; set; }
}

public class DeclineTableBookingRequest
{
    [MaxLength(250, ErrorMessage = "Reason cannot exceed 250 characters.")]
    public string? Reason { get; set; }
}

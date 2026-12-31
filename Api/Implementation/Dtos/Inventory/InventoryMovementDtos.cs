using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Infrustructure.Common.Requests;

namespace RestaurantManagement.Implementation.Dtos.Inventory;

public class PurchaseLineInput
{
    public Guid ItemId { get; set; }

    /// <summary>Unit the goods were bought in; must be configured for the item.</summary>
    public Guid UnitId { get; set; }

    public decimal Quantity { get; set; }

    /// <summary>Cost of one purchase unit, not one base unit.</summary>
    public decimal UnitCost { get; set; }
}

public class RecordPurchaseRequest
{
    public Guid LocationId { get; set; }

    /// <summary>When the goods arrived. Defaults to now.</summary>
    public DateTime? ReceivedAt { get; set; }

    [MaxLength(300)]
    public string? Note { get; set; }

    public List<PurchaseLineInput> Lines { get; set; } = new();
}

public class PurchaseLineDto
{
    public Guid ItemId { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public string? Sku { get; init; }
    public Guid UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal FactorToBase { get; init; }
    public decimal QuantityInBase { get; init; }
    public string BaseUnitCode { get; init; } = string.Empty;
    public decimal UnitCost { get; init; }
    public decimal CostPerBaseUnit { get; init; }
    public decimal LineTotal { get; init; }
}

public class PurchaseReceiptDto
{
    public Guid Id { get; init; }
    public string Reference { get; init; } = string.Empty;
    public Guid LocationId { get; init; }
    public string LocationName { get; init; } = string.Empty;
    public DateTime ReceivedAt { get; init; }

    /// <summary>Branch that recorded it; a shared store shows records of every branch using it.</summary>
    public string BranchName { get; init; } = string.Empty;
    public string? Note { get; init; }
    public decimal TotalCost { get; init; }
    public Guid? CreatedByUserId { get; init; }
    public DateTime CreatedAt { get; init; }
    public List<PurchaseLineDto> Lines { get; init; } = new();
}

public class PurchasesQuery : PagedRequest
{
    public Guid? LocationId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

public class TransferLineInput
{
    public Guid ItemId { get; set; }
    public Guid UnitId { get; set; }
    public decimal Quantity { get; set; }
}

public class CreateTransferRequest
{
    public Guid FromLocationId { get; set; }
    public Guid ToLocationId { get; set; }

    [MaxLength(300)]
    public string? Note { get; set; }

    public List<TransferLineInput> Lines { get; set; } = new();
}

public class TransferLineDto
{
    public Guid ItemId { get; init; }
    public string ItemName { get; init; } = string.Empty;
    public string? Sku { get; init; }
    public Guid UnitId { get; init; }
    public string UnitCode { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal FactorToBase { get; init; }
    public decimal QuantityInBase { get; init; }
    public string BaseUnitCode { get; init; } = string.Empty;
    public decimal UnitCost { get; init; }
    public decimal LineTotal { get; init; }
}

public class StockTransferDto
{
    public Guid Id { get; init; }
    public string Reference { get; init; } = string.Empty;
    public Guid FromLocationId { get; init; }
    public string FromLocationName { get; init; } = string.Empty;
    public Guid ToLocationId { get; init; }
    public string ToLocationName { get; init; } = string.Empty;

    /// <summary>Branch that recorded it; a shared store shows records of every branch using it.</summary>
    public string BranchName { get; init; } = string.Empty;
    public string? Note { get; init; }
    public decimal TotalCost { get; init; }
    public Guid? CreatedByUserId { get; init; }
    public DateTime CreatedAt { get; init; }
    public List<TransferLineDto> Lines { get; init; } = new();
}

public class TransfersQuery : PagedRequest
{
    public Guid? FromLocationId { get; set; }
    public Guid? ToLocationId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

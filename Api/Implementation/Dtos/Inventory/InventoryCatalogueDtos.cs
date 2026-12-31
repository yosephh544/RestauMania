using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Infrustructure.Enums.Inventory;

namespace RestaurantManagement.Implementation.Dtos.Inventory;

public class InventoryCategoryDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? NameAm { get; init; }
    public string? Description { get; init; }
    public int SortOrder { get; init; }
    public bool IsActive { get; init; }
    public int ItemCount { get; init; }
}

public class SaveInventoryCategoryRequest
{
    [Required, MaxLength(80)]
    public string Name { get; set; } = default!;

    [MaxLength(80)]
    public string? NameAm { get; set; }

    [MaxLength(300)]
    public string? Description { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

public class InventoryUnitDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? NameAm { get; init; }
    public string Kind { get; init; } = string.Empty;
    public int DisplayOrder { get; init; }
    public bool IsActive { get; init; }
}

public class CreateInventoryUnitRequest
{
    [Required, MaxLength(20)]
    public string Code { get; set; } = default!;

    [Required, MaxLength(60)]
    public string Name { get; set; } = default!;

    [MaxLength(60)]
    public string? NameAm { get; set; }

    public UnitKind Kind { get; set; } = UnitKind.Count;

    public int DisplayOrder { get; set; }
}

/// <summary>A store the current branch can use.</summary>
public class InventoryLocationDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;

    /// <summary>Other branches use this store too, so its stock is theirs as well.</summary>
    public bool IsShared { get; init; }

    /// <summary>Prepared orders in this branch take ingredients from here.</summary>
    public bool IsOrderStore { get; init; }

    /// <summary>New purchases in this branch go here unless another store is picked.</summary>
    public bool IsPurchaseStore { get; init; }
}

public class SaveInventoryStoreRequest
{
    [Required, MaxLength(80)]
    public string Name { get; set; } = default!;

    /// <summary>Every branch uses the store, including branches added later.</summary>
    public bool AllBranches { get; set; }

    /// <summary>Branches that use the store. Ignored when <see cref="AllBranches"/> is set.</summary>
    public List<Guid>? BranchIds { get; set; }

    public bool IsActive { get; set; } = true;
}

public class SetBranchStoresRequest
{
    public Guid OrderStoreId { get; set; }
    public Guid PurchaseStoreId { get; set; }
}

public class InventoryStoreDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public bool AllBranches { get; init; }
    public List<Guid> BranchIds { get; init; } = new();
    public bool IsActive { get; init; }
    public int ItemsInStock { get; init; }
    public decimal StockValue { get; init; }
}

public class BranchStoresDto
{
    public Guid BranchId { get; init; }
    public string BranchName { get; init; } = string.Empty;

    /// <summary>Null when the branch has no store yet.</summary>
    public Guid? OrderStoreId { get; init; }
    public Guid? PurchaseStoreId { get; init; }
}

public class InventoryStoreSetupDto
{
    /// <summary>Managers see the setup of their branches but cannot change it.</summary>
    public bool CanEdit { get; init; }
    public List<InventoryStoreDto> Stores { get; init; } = new();
    public List<BranchStoresDto> Branches { get; init; } = new();
}

public class InventoryItemUnitDto
{
    public Guid UnitId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public decimal FactorToBase { get; init; }
    public bool IsDefaultPurchase { get; init; }
}

public class InventoryItemDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? NameAm { get; init; }
    public string? Sku { get; init; }
    public string? Notes { get; init; }
    public Guid CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public Guid BaseUnitId { get; init; }
    public string BaseUnitCode { get; init; } = string.Empty;
    public string BaseUnitName { get; init; } = string.Empty;
    public decimal MinQuantity { get; init; }
    public bool IsActive { get; init; }
    public List<InventoryItemUnitDto> Units { get; init; } = new();
}

public class InventoryItemUnitInput
{
    public Guid UnitId { get; set; }

    /// <summary>Base units contained in one of this unit (e.g. 750 for a 750 ml bottle).</summary>
    public decimal FactorToBase { get; set; }

    public bool IsDefaultPurchase { get; set; }
}

public class SaveInventoryItemRequest
{
    [Required, MaxLength(120)]
    public string Name { get; set; } = default!;

    [MaxLength(120)]
    public string? NameAm { get; set; }

    [MaxLength(40)]
    public string? Sku { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public Guid CategoryId { get; set; }

    public Guid BaseUnitId { get; set; }

    /// <summary>Reorder point in base units. Zero disables low-stock alerts.</summary>
    public decimal MinQuantity { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Additional purchase/display units. The base unit is added automatically.</summary>
    public List<InventoryItemUnitInput> Units { get; set; } = new();
}

public class InventoryItemsQuery
{
    public string? Search { get; set; }
    public Guid? CategoryId { get; set; }
    public bool IncludeInactive { get; set; }
}

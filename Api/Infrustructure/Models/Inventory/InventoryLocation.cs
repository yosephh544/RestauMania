using RestaurantManagement.Infrustructure.Models.Common;

namespace RestaurantManagement.Infrustructure.Models.Inventory;

/// <summary>
/// A store that holds stock. Owners create as many as they need and decide which branches
/// use each one, so a store can belong to one branch, be shared by several, or serve them all.
/// </summary>
public class InventoryLocation : RestaurantScopedEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Used by every branch, including branches added later. <see cref="Branches"/> is then empty.</summary>
    public bool AllBranches { get; set; }

    public ICollection<InventoryLocationBranch> Branches { get; set; } = new List<InventoryLocationBranch>();
    public ICollection<InventoryBalance> Balances { get; set; } = new List<InventoryBalance>();
}

/// <summary>A branch that uses a store. Not branch-scoped: an owner sees the links of every branch.</summary>
public class InventoryLocationBranch
{
    public Guid LocationId { get; set; }
    public InventoryLocation Location { get; set; } = default!;

    public Guid BranchId { get; set; }
    public Tenancy.Branch Branch { get; set; } = default!;
}

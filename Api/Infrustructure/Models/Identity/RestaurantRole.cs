using RestaurantManagement.Infrustructure.Models.Common;

namespace RestaurantManagement.Infrustructure.Models.Identity;

/// <summary>
/// A restaurant's own permission set for one shared role. Roles (Manager, Cashier, ...) are
/// platform-wide, so an Owner's edit must not change them for every tenant: the first edit
/// creates this row and the restaurant uses its permissions from then on. Restaurants without
/// a row keep the platform defaults in <see cref="RolePermission"/>.
/// </summary>
public class RestaurantRole : RestaurantScopedEntity
{
    public Guid Id { get; set; }
    public Guid RoleId { get; set; }
    public Role Role { get; set; } = default!;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedByUserId { get; set; }
    public ICollection<RestaurantRolePermission> Permissions { get; set; } = new List<RestaurantRolePermission>();
}

public class RestaurantRolePermission
{
    public Guid RestaurantRoleId { get; set; }
    public RestaurantRole RestaurantRole { get; set; } = default!;
    public Guid PermissionId { get; set; }
    public Permission Permission { get; set; } = default!;
}

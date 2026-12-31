namespace RestaurantManagement.Infrustructure.Models.Tenancy;

/// <summary>Tenant root. Branding and contact details are shared by every branch.</summary>
public class Restaurant
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;

    /// <summary>URL-safe identifier used by the platform console and public menu links.</summary>
    public string Slug { get; set; } = default!;

    public string? Description { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? LogoUrl { get; set; }
    public string? CoverImageUrl { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Platform kill switch for the inventory module. Branch-level inventory settings
    /// only take effect while this is true, so the SuperAdmin can withdraw the module
    /// from a restaurant without touching every branch.
    /// </summary>
    public bool InventoryAllowed { get; set; } = true;

    /// <summary>
    /// Platform switch for online customer services: ordering and table booking.
    /// Every active restaurant always has a public menu link and QR code; while this
    /// is true customers can also order and book from it. Off by default because
    /// only some restaurants use it.
    /// </summary>
    public bool OnlineServicesAllowed { get; set; }

    /// <summary>
    /// Platform switch for the finance module (expenses, payroll, other income and the
    /// profit report). Off by default; the SuperAdmin enables it per restaurant.
    /// </summary>
    public bool FinanceAllowed { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Branch> Branches { get; set; } = new List<Branch>();
    public ICollection<RestaurantPhoto> Photos { get; set; } = new List<RestaurantPhoto>();
}

/// <summary>One physical location of a restaurant. Operational data hangs off the branch.</summary>
public class Branch : Common.RestaurantScopedEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public string Code { get; set; } = default!;
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? MapUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>A gallery image shown on the restaurant profile and public page.</summary>
public class RestaurantPhoto : Common.RestaurantScopedEntity
{
    public Guid Id { get; set; }
    public string Url { get; set; } = default!;
    public string? Caption { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

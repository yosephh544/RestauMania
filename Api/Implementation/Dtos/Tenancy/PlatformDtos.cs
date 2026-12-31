using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Implementation.Dtos.Tenancy;

public class RestaurantSummaryDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = default!;
    public string Slug { get; init; } = default!;
    public string? LogoUrl { get; init; }
    public string? CoverImageUrl { get; init; }
    public string? City { get; init; }
    public string? Country { get; init; }
    public bool IsActive { get; init; }
    public int BranchCount { get; init; }
    public int StaffCount { get; init; }
    public int MenuItemCount { get; init; }
    public int TableCount { get; init; }
    public bool HasOwner { get; init; }
    public bool InventoryAllowed { get; init; }
    public bool OnlineServicesAllowed { get; init; }
    public bool FinanceAllowed { get; init; }
    public int OnboardingCompleted { get; init; }
    public int OnboardingTotal { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class RestaurantDetailDto : RestaurantSummaryDto
{
    public string? Description { get; init; }
    public string? Phone { get; init; }
    public string? Email { get; init; }
    public string? Website { get; init; }
    public string? Address { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public OnboardingDto Onboarding { get; init; } = new();
    public List<BranchDto> Branches { get; init; } = new();
    public List<RestaurantPhotoDto> Photos { get; init; } = new();
}

/// <summary>Guided setup state so the SuperAdmin can see what a tenant still needs.</summary>
public class OnboardingDto
{
    public bool ProfileComplete { get; init; }
    public bool HasBranch { get; init; }
    public bool HasOwner { get; init; }
    public bool HasMenu { get; init; }
    public bool HasTables { get; init; }
    public int Completed { get; init; }
    public int Total { get; init; } = 5;
}

public class UpdateRestaurantModulesRequest
{
    public bool InventoryAllowed { get; set; }

    /// <summary>Online services (ordering and booking) switch. Omit to leave it unchanged.</summary>
    public bool? OnlineServicesAllowed { get; set; }

    /// <summary>Finance module switch. Omit to leave it unchanged.</summary>
    public bool? FinanceAllowed { get; set; }
}

public class RestaurantPhotoDto
{
    public Guid Id { get; init; }
    public Guid RestaurantId { get; init; }
    public string Url { get; init; } = default!;
    public string? Caption { get; init; }
    public int SortOrder { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class BranchDto
{
    public Guid Id { get; init; }
    public Guid RestaurantId { get; init; }
    public string Name { get; init; } = default!;
    public string Code { get; init; } = default!;
    public string? Phone { get; init; }
    public string? Address { get; init; }
    public string? City { get; init; }
    public string? MapUrl { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

public class CreateRestaurantRequest
{
    [Required, MaxLength(120)]
    public string Name { get; set; } = default!;

    [MaxLength(80)]
    public string? Slug { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    [MaxLength(30)]
    public string? Phone { get; set; }

    [EmailAddress, MaxLength(120)]
    public string? Email { get; set; }

    [MaxLength(200)]
    public string? Website { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    [MaxLength(80)]
    public string? City { get; set; }

    [MaxLength(80)]
    public string? Country { get; set; }

    [MaxLength(400)]
    public string? LogoUrl { get; set; }

    [MaxLength(400)]
    public string? CoverImageUrl { get; set; }

    public bool IsActive { get; set; } = true;
}

public class UpdateRestaurantRequest
{
    [MaxLength(120)]
    public string? Name { get; set; }

    [MaxLength(80)]
    public string? Slug { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    [MaxLength(30)]
    public string? Phone { get; set; }

    [EmailAddress, MaxLength(120)]
    public string? Email { get; set; }

    [MaxLength(200)]
    public string? Website { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    [MaxLength(80)]
    public string? City { get; set; }

    [MaxLength(80)]
    public string? Country { get; set; }

    [MaxLength(400)]
    public string? LogoUrl { get; set; }

    [MaxLength(400)]
    public string? CoverImageUrl { get; set; }

    public bool? IsActive { get; set; }
}

public class SetActiveRequest
{
    public bool IsActive { get; set; }
}

public enum RestaurantBrandImage
{
    Logo = 0,
    Cover = 1
}

public class CreateRestaurantPhotoRequest
{
    [Required, MaxLength(400)]
    public string Url { get; set; } = default!;

    [MaxLength(120)]
    public string? Caption { get; set; }

    public int SortOrder { get; set; }
}

public class CreateBranchRequest
{
    [Required, MaxLength(120)]
    public string Name { get; set; } = default!;

    [Required, MaxLength(20)]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "Code can only contain letters, numbers, dashes and underscores.")]
    public string Code { get; set; } = default!;

    [MaxLength(30)]
    public string? Phone { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    [MaxLength(80)]
    public string? City { get; set; }

    [MaxLength(400)]
    public string? MapUrl { get; set; }

    public bool IsActive { get; set; } = true;
}

public class UpdateBranchRequest
{
    [MaxLength(120)]
    public string? Name { get; set; }

    [MaxLength(20)]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "Code can only contain letters, numbers, dashes and underscores.")]
    public string? Code { get; set; }

    [MaxLength(30)]
    public string? Phone { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    [MaxLength(80)]
    public string? City { get; set; }

    [MaxLength(400)]
    public string? MapUrl { get; set; }

    public bool? IsActive { get; set; }
}

using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Implementation.Dtos.Common;

namespace RestaurantManagement.Implementation.Dtos.Configuration;

public class RestaurantSettingsDto
{
    public Guid? RestaurantId { get; init; }
    public Guid? BranchId { get; init; }
    public string Restaurant { get; init; } = default!;
    public string Branch { get; init; } = default!;
    public string? Slug { get; init; }
    public string? LogoUrl { get; init; }
    public string? CoverImageUrl { get; init; }
    public string? Email { get; init; }
    public string? Website { get; init; }
    public string? City { get; init; }
    public string? Phone { get; init; }
    public string? Address { get; init; }
    public decimal TaxRate { get; init; }
    public bool PricesIncludeTax { get; init; }
    public decimal ServiceCharge { get; init; }
    /// <summary>Packaging fee added to takeaway bills only.</summary>
    public decimal TakeawayFee { get; init; }
    public List<decimal> TipPresets { get; init; } = new();
    public bool Cash { get; init; }
    public bool Qr { get; init; }
    public bool PhonePay { get; init; }
    public string? WebhookSecret { get; init; }
    public string? Telebirr { get; init; }
    public string? Cbe { get; init; }
    public Dictionary<string, string?> ProviderAccounts { get; init; } = new(StringComparer.Ordinal);
    public string? AccountName { get; init; }
    public string? PaymentQr { get; init; }
    /// <summary>Platform switch set by the SuperAdmin for the whole restaurant.</summary>
    public bool InventoryAllowed { get; init; }
    /// <summary>Platform switch for online ordering and booking from the public menu.</summary>
    public bool OnlineServicesAllowed { get; init; }
    /// <summary>Platform switch for the finance module.</summary>
    public bool FinanceAllowed { get; init; }
    public bool InventoryBlockNegativeStock { get; init; }
    public decimal InventoryAdjustmentApprovalThreshold { get; init; }
}

public class UpdateRestaurantSettingsRequest : BranchTargetRequest
{
    /// <summary>Copy tax, fees and tip presets to the other chosen branches.</summary>
    public bool ApplyBilling { get; set; } = true;

    /// <summary>Copy payment methods and payout accounts to the other chosen branches.</summary>
    public bool ApplyPayments { get; set; } = true;

    [Required, MaxLength(120)]
    public string Restaurant { get; set; } = default!;

    [Required, MaxLength(120)]
    public string Branch { get; set; } = default!;

    [MaxLength(30)]
    public string? Phone { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    [Range(0, 100)]
    public decimal TaxRate { get; set; }

    public bool PricesIncludeTax { get; set; }

    [Range(0, 100)]
    public decimal ServiceCharge { get; set; }

    /// <summary>Packaging fee added to takeaway bills only.</summary>
    [Range(0, 10000)]
    public decimal TakeawayFee { get; set; }

    public List<decimal> TipPresets { get; set; } = new();

    public bool Cash { get; set; }
    public bool Qr { get; set; }
    public bool PhonePay { get; set; }

    [MaxLength(250)]
    public string? WebhookSecret { get; set; }

    [MaxLength(30)]
    public string? Telebirr { get; set; }

    [MaxLength(30)]
    public string? Cbe { get; set; }

    public Dictionary<string, string?>? ProviderAccounts { get; set; }

    [MaxLength(120)]
    public string? AccountName { get; set; }

    [MaxLength(400)]
    public string? PaymentQr { get; set; }
}

/// <summary>SuperAdmin-controlled inventory configuration. Changes are audited with old/new values.</summary>
public class UpdateInventorySettingsRequest : BranchTargetRequest
{
    public bool BlockNegativeStock { get; set; }

    /// <summary>Value (quantity x unit cost) above which adjustments require approval. Zero approves nothing automatically.</summary>
    [Range(0, 1000000000)]
    public decimal ApprovalThreshold { get; set; }
}

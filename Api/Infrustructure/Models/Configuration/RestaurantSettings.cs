using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Models.Common;

namespace RestaurantManagement.Infrustructure.Models.Configuration;

/// <summary>Single-row restaurant configuration used by the dashboard, receipts and payment sheet.</summary>
public class RestaurantSettings : BranchScopedEntity
{
    public Guid Id { get; set; }
    public string RestaurantName { get; set; } = "Restaurant";
    public string BranchName { get; set; } = "Main Branch";
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public decimal TaxRate { get; set; } = 15m;
    public bool PricesIncludeTax { get; set; }
    public decimal ServiceCharge { get; set; }

    /// <summary>Packaging fee added to takeaway bills only.</summary>
    public decimal TakeawayFee { get; set; }

    public string TipPresetsCsv { get; set; } = "0,10,15,20";
    public bool CashEnabled { get; set; } = true;
    public bool QrEnabled { get; set; } = true;
    public bool PhonePayEnabled { get; set; } = true;
    public string? WebhookSecret { get; set; }

    /// <summary>Telebirr number customers transfer the bill amount to.</summary>
    public string? TelebirrNumber { get; set; }

    /// <summary>CBE account number customers transfer the bill amount to.</summary>
    public string? CbeAccountNumber { get; set; }

    /// <summary>Receiving account numbers for Cheki-verified banks and wallets, keyed by provider code.</summary>
    public string ProviderAccountsJson { get; set; } = "{}";

    /// <summary>Name the restaurant account is registered under, shown with the numbers.</summary>
    public string? AccountHolderName { get; set; }

    /// <summary>Optional link to the restaurant's payment QR image shown on tables.</summary>
    public string? PaymentQrUrl { get; set; }

    /// <summary>
    /// When true, kitchen preparation is blocked if recipe-linked ingredients are insufficient.
    /// When false (default), preparation continues, negative balances are recorded and surfaced as warnings.
    /// </summary>
    public bool InventoryBlockNegativeStock { get; set; }

    /// <summary>
    /// Adjustment or count-variance value (quantity x unit cost) above which manager approval is required.
    /// Zero means every one needs approval. Waste, counts and corrections all follow it.
    /// </summary>
    public decimal InventoryAdjustmentApprovalThreshold { get; set; }

    /// <summary>Inventory figure the profit report uses as the cost of stock.</summary>
    public StockCostMethod FinanceStockCostMethod { get; set; } = StockCostMethod.Purchases;

    /// <summary>
    /// When true (default), tax charged on orders is money held for the tax office and is
    /// left out of sales in the profit report. Turn off to count sales with tax included.
    /// </summary>
    public bool FinanceDeductSalesTax { get; set; } = true;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Store that prepared orders take ingredients from. Null uses the branch's first store.</summary>
    public Guid? InventoryOrderStoreId { get; set; }

    /// <summary>Store new purchases go to by default. Null uses the branch's first store.</summary>
    public Guid? InventoryPurchaseStoreId { get; set; }
}

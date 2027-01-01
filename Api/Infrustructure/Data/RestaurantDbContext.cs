using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Models.Common;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Menu;
using RestaurantManagement.Infrustructure.Models.Orders;
using RestaurantManagement.Infrustructure.Models.Billing;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Models.Finance;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Enums.Identity;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Enums.Billing;
using RestaurantManagement.Infrustructure.Enums.Menu;
using RestaurantManagement.Infrustructure.Enums.Inventory;

namespace RestaurantManagement.Infrustructure.Data;

public class RestaurantDbContext : DbContext
{
    private readonly ITenantContext? _tenant;

    public RestaurantDbContext(DbContextOptions<RestaurantDbContext> options, ITenantContext? tenant = null)
        : base(options)
    {
        _tenant = tenant;
    }

    // Tenant filters are disabled for design-time tooling, tests and explicit bypass scopes.
    public bool TenantFiltersDisabled => _tenant is null || _tenant.BypassFilters;
    public Guid TenantRestaurantId => _tenant?.RestaurantId ?? Guid.Empty;
    public Guid TenantBranchId => _tenant?.BranchId ?? Guid.Empty;

    // ── Tenancy ─────────────────────────────────────────────────────────────
    public DbSet<Restaurant> Restaurants { get; set; }
    public DbSet<Branch> Branches { get; set; }
    public DbSet<RestaurantPhoto> RestaurantPhotos { get; set; }

    // ── Identity ────────────────────────────────────────────────────────────
    public DbSet<User> Users { get; set; }
    public DbSet<UserBranch> UserBranches { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<PasswordResetRequest> PasswordResetRequests { get; set; }
    public DbSet<Shift> Shifts { get; set; }
    public DbSet<UserShift> UserShifts { get; set; }
    public DbSet<ShiftException> ShiftExceptions { get; set; }

    // ── Menu Catalog ─────────────────────────────────────────────────────────
    public DbSet<MenuCategory> MenuCategories { get; set; }
    public DbSet<MenuItem> MenuItems { get; set; }

    // ── Core Operations ───────────────────────────────────────────────────────
    public DbSet<Order> Orders { get; set; }
    public DbSet<OrderItem> OrderItems { get; set; }
    public DbSet<OrderCancellation> OrderCancellations { get; set; }
    public DbSet<CustomerOrder> CustomerOrders { get; set; }
    public DbSet<CustomerOrderItem> CustomerOrderItems { get; set; }
    public DbSet<TableBooking> TableBookings { get; set; }

    // ── Financial & Gateway ───────────────────────────────────────────────────
    public DbSet<Payment> Payments { get; set; }
    public DbSet<WaiterTip> WaiterTips { get; set; }

    // ── Roles & Permissions ───────────────────────────────────────────────────
    public DbSet<Role> Roles { get; set; }
    public DbSet<Permission> Permissions { get; set; }
    public DbSet<RolePermission> RolePermissions { get; set; }
    public DbSet<RestaurantRole> RestaurantRoles { get; set; }
    public DbSet<RestaurantRolePermission> RestaurantRolePermissions { get; set; }

    // ── Dining & Billing ─────────────────────────────────────────────────────
    public DbSet<RestaurantTable> RestaurantTables { get; set; }
    public DbSet<DiningSession> DiningSessions { get; set; }
    public DbSet<Bill> Bills { get; set; }
    public DbSet<BillItem> BillItems { get; set; }
    public DbSet<BillAudit> BillAudits { get; set; }

    // ── Configuration ────────────────────────────────────────────────────────
    public DbSet<RestaurantSettings> RestaurantSettings { get; set; }
    public DbSet<DailyNumberSequence> DailyNumberSequences { get; set; }
    public DbSet<PaymentProviderSetting> PaymentProviderSettings { get; set; }

    // ── Inventory ────────────────────────────────────────────────────────────
    public DbSet<InventorySettingAudit> InventorySettingAudits { get; set; }
    public DbSet<InventoryCategory> InventoryCategories { get; set; }
    public DbSet<UnitOfMeasure> UnitsOfMeasure { get; set; }
    public DbSet<InventoryItem> InventoryItems { get; set; }
    public DbSet<InventoryItemUnit> InventoryItemUnits { get; set; }
    public DbSet<InventoryLocation> InventoryLocations { get; set; }
    public DbSet<InventoryLocationBranch> InventoryLocationBranches { get; set; }
    public DbSet<InventoryBalance> InventoryBalances { get; set; }
    public DbSet<StockTransaction> StockTransactions { get; set; }
    public DbSet<StockAdjustment> StockAdjustments { get; set; }
    public DbSet<PurchaseReceipt> PurchaseReceipts { get; set; }
    public DbSet<PurchaseReceiptLine> PurchaseReceiptLines { get; set; }
    public DbSet<StockTransfer> StockTransfers { get; set; }
    public DbSet<StockTransferLine> StockTransferLines { get; set; }
    public DbSet<MenuItemRecipeLine> MenuItemRecipeLines { get; set; }

    // Finance
    public DbSet<FinanceCategory> FinanceCategories { get; set; }
    public DbSet<FinanceEntry> FinanceEntries { get; set; }
    public DbSet<RecurringExpense> RecurringExpenses { get; set; }
    public DbSet<FinanceEmployee> FinanceEmployees { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Schema table naming (snake_case to match documentation) ───────────
        modelBuilder.Entity<Restaurant>().ToTable("restaurants");
        modelBuilder.Entity<Branch>().ToTable("branches");
        modelBuilder.Entity<RestaurantPhoto>().ToTable("restaurant_photos");
        modelBuilder.Entity<User>().ToTable("users");
        modelBuilder.Entity<RefreshToken>().ToTable("refresh_tokens");
        modelBuilder.Entity<PasswordResetRequest>().ToTable("password_reset_requests");
        modelBuilder.Entity<Shift>().ToTable("shifts");
        modelBuilder.Entity<ShiftException>().ToTable("shift_exceptions");
        modelBuilder.Entity<MenuCategory>().ToTable("menu_categories");
        modelBuilder.Entity<MenuItem>().ToTable("menu_items");
        modelBuilder.Entity<Order>().ToTable("orders");
        modelBuilder.Entity<OrderItem>().ToTable("order_items");
        modelBuilder.Entity<OrderCancellation>().ToTable("order_cancellations");
        modelBuilder.Entity<CustomerOrder>().ToTable("customer_orders");
        modelBuilder.Entity<CustomerOrderItem>().ToTable("customer_order_items");
        modelBuilder.Entity<TableBooking>().ToTable("table_bookings");
        modelBuilder.Entity<Payment>().ToTable("payments");
        modelBuilder.Entity<WaiterTip>().ToTable("waiter_tips");
        modelBuilder.Entity<Role>().ToTable("roles");
        modelBuilder.Entity<Permission>().ToTable("permissions");
        modelBuilder.Entity<RolePermission>().ToTable("role_permissions");
        modelBuilder.Entity<RestaurantRole>().ToTable("restaurant_roles");
        modelBuilder.Entity<RestaurantRolePermission>().ToTable("restaurant_role_permissions");
        modelBuilder.Entity<RestaurantTable>().ToTable("restaurant_tables");
        modelBuilder.Entity<DiningSession>().ToTable("dining_sessions");
        modelBuilder.Entity<Bill>().ToTable("bills");
        modelBuilder.Entity<BillItem>().ToTable("bill_items");
        modelBuilder.Entity<BillAudit>().ToTable("bill_audits");
        modelBuilder.Entity<RestaurantSettings>().ToTable("restaurant_settings");
        modelBuilder.Entity<DailyNumberSequence>().ToTable("daily_number_sequences");
        modelBuilder.Entity<PaymentProviderSetting>().ToTable("payment_provider_settings");
        modelBuilder.Entity<InventorySettingAudit>().ToTable("inventory_setting_audits");
        modelBuilder.Entity<InventoryCategory>().ToTable("inventory_categories");
        modelBuilder.Entity<UnitOfMeasure>().ToTable("units_of_measure");
        modelBuilder.Entity<InventoryItem>().ToTable("inventory_items");
        modelBuilder.Entity<InventoryItemUnit>().ToTable("inventory_item_units");
        modelBuilder.Entity<InventoryLocation>().ToTable("inventory_locations");
        modelBuilder.Entity<InventoryLocationBranch>().ToTable("inventory_location_branches");
        modelBuilder.Entity<InventoryBalance>().ToTable("inventory_balances");
        modelBuilder.Entity<StockTransaction>().ToTable("stock_transactions");
        modelBuilder.Entity<StockAdjustment>().ToTable("stock_adjustments");
        modelBuilder.Entity<PurchaseReceipt>().ToTable("purchase_receipts");
        modelBuilder.Entity<PurchaseReceiptLine>().ToTable("purchase_receipt_lines");
        modelBuilder.Entity<StockTransfer>().ToTable("stock_transfers");
        modelBuilder.Entity<StockTransferLine>().ToTable("stock_transfer_lines");
        modelBuilder.Entity<MenuItemRecipeLine>().ToTable("menu_item_recipe_lines");
        modelBuilder.Entity<FinanceCategory>().ToTable("finance_categories");
        modelBuilder.Entity<FinanceEntry>().ToTable("finance_entries");
        modelBuilder.Entity<RecurringExpense>().ToTable("finance_recurring_expenses");
        modelBuilder.Entity<FinanceEmployee>().ToTable("finance_employees");

        modelBuilder.Entity<Restaurant>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(r => r.Name).IsRequired().HasMaxLength(120);
            entity.Property(r => r.Slug).IsRequired().HasMaxLength(80);
            entity.HasIndex(r => r.Slug).IsUnique();
            entity.Property(r => r.Description).HasMaxLength(1000);
            entity.Property(r => r.Phone).HasMaxLength(30);
            entity.Property(r => r.Email).HasMaxLength(120);
            entity.Property(r => r.Website).HasMaxLength(200);
            entity.Property(r => r.Address).HasMaxLength(250);
            entity.Property(r => r.City).HasMaxLength(80);
            entity.Property(r => r.Country).HasMaxLength(80);
            entity.Property(r => r.LogoUrl).HasMaxLength(400);
            entity.Property(r => r.CoverImageUrl).HasMaxLength(400);
            entity.Property(r => r.IsActive).HasDefaultValue(true);
            entity.Property(r => r.InventoryAllowed).HasDefaultValue(true);
            entity.Property(r => r.OnlineServicesAllowed).HasDefaultValue(false);
            entity.Property(r => r.FinanceAllowed).HasDefaultValue(false);
            entity.Property(r => r.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.HasMany(r => r.Branches).WithOne(b => b.Restaurant!)
                .HasForeignKey(b => b.RestaurantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(r => r.Photos).WithOne(p => p.Restaurant!)
                .HasForeignKey(p => p.RestaurantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Branch>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(b => b.Name).IsRequired().HasMaxLength(120);
            entity.Property(b => b.Code).IsRequired().HasMaxLength(20);
            entity.Property(b => b.Phone).HasMaxLength(30);
            entity.Property(b => b.Address).HasMaxLength(250);
            entity.Property(b => b.City).HasMaxLength(80);
            entity.Property(b => b.MapUrl).HasMaxLength(400);
            entity.Property(b => b.IsActive).HasDefaultValue(true);
            entity.Property(b => b.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.HasIndex(b => new { b.RestaurantId, b.Code }).IsUnique();
            entity.HasIndex(b => b.RestaurantId);
        });

        modelBuilder.Entity<RestaurantPhoto>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(p => p.Url).IsRequired().HasMaxLength(400);
            entity.Property(p => p.Caption).HasMaxLength(120);
            entity.Property(p => p.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.HasIndex(p => new { p.RestaurantId, p.SortOrder });
        });

        modelBuilder.Entity<DailyNumberSequence>(entity =>
        {
            entity.HasKey(s => new { s.BranchId, s.Kind, s.DayKey });
            entity.Property(s => s.Kind).HasMaxLength(10);
            entity.Property(s => s.DayKey).HasMaxLength(10);
            entity.HasIndex(s => s.BranchId);
        });

        modelBuilder.Entity<RestaurantSettings>(entity =>
        {
            entity.HasOne<InventoryLocation>().WithMany()
                .HasForeignKey(s => s.InventoryOrderStoreId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<InventoryLocation>().WithMany()
                .HasForeignKey(s => s.InventoryPurchaseStoreId).OnDelete(DeleteBehavior.Restrict);
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => s.BranchId).IsUnique();
            entity.Property(s => s.RestaurantName).IsRequired().HasMaxLength(120);
            entity.Property(s => s.BranchName).IsRequired().HasMaxLength(120);
            entity.Property(s => s.Phone).HasMaxLength(30);
            entity.Property(s => s.Address).HasMaxLength(250);
            entity.Property(s => s.TaxRate).HasPrecision(5, 2);
            entity.Property(s => s.ServiceCharge).HasPrecision(5, 2);
            entity.Property(s => s.TakeawayFee).HasPrecision(10, 2);
            entity.Property(s => s.TipPresetsCsv).HasMaxLength(100);
            entity.Property(s => s.WebhookSecret).HasMaxLength(250);
            entity.Property(s => s.TelebirrNumber).HasMaxLength(30);
            entity.Property(s => s.CbeAccountNumber).HasMaxLength(30);
            entity.Property(s => s.ProviderAccountsJson).IsRequired().HasMaxLength(1000).HasDefaultValue("{}");
            entity.Property(s => s.AccountHolderName).HasMaxLength(120);
            entity.Property(s => s.PaymentQrUrl).HasMaxLength(400);
            entity.Property(s => s.InventoryAdjustmentApprovalThreshold).HasPrecision(18, 2);
            entity.Property(s => s.FinanceStockCostMethod).HasConversion<string>().HasMaxLength(20)
                .HasDefaultValue(StockCostMethod.Purchases).HasSentinel(StockCostMethod.Purchases);
            entity.Property(s => s.FinanceDeductSalesTax).HasDefaultValue(true).HasSentinel(true);
        });

        modelBuilder.Entity<InventorySettingAudit>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.SettingKey).IsRequired().HasMaxLength(80);
            entity.Property(a => a.OldValue).HasMaxLength(200);
            entity.Property(a => a.NewValue).HasMaxLength(200);
            entity.Property(a => a.ChangedByUsername).IsRequired().HasMaxLength(120);
            entity.HasIndex(a => a.ChangedAt);
        });

        modelBuilder.Entity<PaymentProviderSetting>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(p => p.Code).IsRequired().HasMaxLength(40);
            entity.Property(p => p.Name).IsRequired().HasMaxLength(80);
            entity.Property(p => p.Kind).IsRequired().HasMaxLength(20);
            entity.Property(p => p.ProbeUrl).HasMaxLength(400);
            entity.Property(p => p.IsIntegrated).HasDefaultValue(false);
            entity.Property(p => p.IsAvailable).HasDefaultValue(true);
            entity.HasIndex(p => p.Code).IsUnique();
        });

        modelBuilder.Entity<InventoryCategory>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).IsRequired().HasMaxLength(80);
            entity.Property(c => c.NameAm).HasMaxLength(80);
            entity.Property(c => c.Description).HasMaxLength(300);
            entity.HasIndex(c => new { c.RestaurantId, c.Name }).IsUnique();
        });

        modelBuilder.Entity<UnitOfMeasure>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Code).IsRequired().HasMaxLength(20);
            entity.Property(u => u.Name).IsRequired().HasMaxLength(60);
            entity.Property(u => u.NameAm).HasMaxLength(60);
            entity.Property(u => u.Kind).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(u => u.Code).IsUnique();
        });

        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Name).IsRequired().HasMaxLength(120);
            entity.Property(i => i.NameAm).HasMaxLength(120);
            entity.Property(i => i.Sku).HasMaxLength(40);
            entity.Property(i => i.Notes).HasMaxLength(500);
            entity.Property(i => i.MinQuantity).HasPrecision(18, 3);
            entity.HasIndex(i => new { i.RestaurantId, i.Sku }).IsUnique().HasFilter("[Sku] IS NOT NULL");
            entity.HasIndex(i => i.CategoryId);
            entity.HasOne(i => i.Category).WithMany(c => c.Items)
                .HasForeignKey(i => i.CategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(i => i.BaseUnit).WithMany()
                .HasForeignKey(i => i.BaseUnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InventoryItemUnit>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.FactorToBase).HasPrecision(18, 4);
            entity.HasIndex(u => new { u.ItemId, u.UnitId }).IsUnique();
            entity.HasOne(u => u.Item).WithMany(i => i.Units)
                .HasForeignKey(u => u.ItemId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(u => u.Unit).WithMany(u => u.ItemUnits)
                .HasForeignKey(u => u.UnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InventoryLocation>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Name).IsRequired().HasMaxLength(80);
            entity.HasIndex(l => new { l.RestaurantId, l.Name }).IsUnique();
        });

        modelBuilder.Entity<InventoryLocationBranch>(entity =>
        {
            entity.HasKey(b => new { b.LocationId, b.BranchId });
            entity.HasOne(b => b.Location).WithMany(l => l.Branches)
                .HasForeignKey(b => b.LocationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(b => b.Branch).WithMany()
                .HasForeignKey(b => b.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InventoryBalance>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Quantity).HasPrecision(18, 3);
            entity.Property(b => b.AverageCost).HasPrecision(18, 4);
            entity.Property(b => b.RowVersion).IsRowVersion();
            entity.HasIndex(b => new { b.ItemId, b.LocationId }).IsUnique();
            entity.HasOne(b => b.Item).WithMany(i => i.Balances)
                .HasForeignKey(b => b.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(b => b.Location).WithMany(l => l.Balances)
                .HasForeignKey(b => b.LocationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockTransaction>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.QuantityDelta).HasPrecision(18, 3);
            entity.Property(t => t.UnitCost).HasPrecision(18, 4);
            entity.Property(t => t.Type).HasConversion<string>().HasMaxLength(30);
            entity.Property(t => t.ReferenceType).HasMaxLength(40);
            entity.Property(t => t.Note).HasMaxLength(300);
            entity.HasIndex(t => new { t.ItemId, t.LocationId, t.CreatedAt });
            entity.HasIndex(t => new { t.ReferenceType, t.ReferenceId });
            // One consumption movement per order line and ingredient; a retried
            // preparation transition can never double-deduct.
            entity.HasIndex(t => new { t.ReferenceType, t.ReferenceId, t.ItemId })
                .IsUnique()
                .HasFilter("[ReferenceType] = 'OrderItem'")
                .HasDatabaseName("IX_stock_transactions_order_item_once");
            entity.HasOne(t => t.Item).WithMany()
                .HasForeignKey(t => t.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(t => t.Location).WithMany()
                .HasForeignKey(t => t.LocationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockAdjustment>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Kind).HasConversion<string>().HasMaxLength(30);
            entity.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            entity.Property(a => a.QuantityDelta).HasPrecision(18, 3);
            entity.Property(a => a.UnitCost).HasPrecision(18, 4);
            entity.Property(a => a.Value).HasPrecision(18, 2);
            entity.Property(a => a.Note).HasMaxLength(300);
            entity.HasIndex(a => new { a.LocationId, a.Status });
            entity.HasIndex(a => new { a.ItemId, a.CreatedAt });
            entity.HasOne(a => a.Item).WithMany()
                .HasForeignKey(a => a.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Location).WithMany()
                .HasForeignKey(a => a.LocationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseReceipt>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Reference).IsRequired().HasMaxLength(40);
            entity.Property(r => r.Note).HasMaxLength(300);
            entity.Property(r => r.TotalCost).HasPrecision(18, 2);
            entity.HasIndex(r => new { r.BranchId, r.Reference }).IsUnique();
            entity.HasIndex(r => r.ReceivedAt);
            entity.HasOne(r => r.Location).WithMany()
                .HasForeignKey(r => r.LocationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseReceiptLine>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Quantity).HasPrecision(18, 3);
            entity.Property(l => l.FactorToBase).HasPrecision(18, 4);
            entity.Property(l => l.QuantityInBase).HasPrecision(18, 3);
            entity.Property(l => l.UnitCost).HasPrecision(18, 4);
            entity.Property(l => l.CostPerBaseUnit).HasPrecision(18, 4);
            entity.Property(l => l.LineTotal).HasPrecision(18, 2);
            entity.HasIndex(l => l.PurchaseReceiptId);
            entity.HasIndex(l => l.ItemId);
            entity.HasOne(l => l.Receipt).WithMany(r => r.Lines)
                .HasForeignKey(l => l.PurchaseReceiptId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(l => l.Item).WithMany()
                .HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(l => l.Unit).WithMany()
                .HasForeignKey(l => l.UnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockTransfer>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Reference).IsRequired().HasMaxLength(40);
            entity.Property(t => t.Note).HasMaxLength(300);
            entity.Property(t => t.TotalCost).HasPrecision(18, 2);
            entity.HasIndex(t => new { t.BranchId, t.Reference }).IsUnique();
            entity.HasIndex(t => t.CreatedAt);
            entity.HasOne(t => t.FromLocation).WithMany()
                .HasForeignKey(t => t.FromLocationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(t => t.ToLocation).WithMany()
                .HasForeignKey(t => t.ToLocationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockTransferLine>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.Quantity).HasPrecision(18, 3);
            entity.Property(l => l.FactorToBase).HasPrecision(18, 4);
            entity.Property(l => l.QuantityInBase).HasPrecision(18, 3);
            entity.Property(l => l.UnitCost).HasPrecision(18, 4);
            entity.Property(l => l.CostPerBaseUnit).HasPrecision(18, 4);
            entity.Property(l => l.LineTotal).HasPrecision(18, 2);
            entity.HasIndex(l => l.StockTransferId);
            entity.HasIndex(l => l.ItemId);
            entity.HasOne(l => l.Transfer).WithMany(t => t.Lines)
                .HasForeignKey(l => l.StockTransferId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(l => l.Item).WithMany()
                .HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(l => l.Unit).WithMany()
                .HasForeignKey(l => l.UnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MenuItemRecipeLine>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.Property(l => l.QuantityInBase).HasPrecision(18, 3);
            entity.HasIndex(l => l.MenuItemId);
            entity.HasIndex(l => new { l.MenuItemId, l.InventoryItemId }).IsUnique();
            entity.HasOne(l => l.MenuItem).WithMany()
                .HasForeignKey(l => l.MenuItemId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(l => l.InventoryItem).WithMany()
                .HasForeignKey(l => l.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FinanceCategory>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).IsRequired().HasMaxLength(80);
            entity.Property(c => c.NameAm).HasMaxLength(80);
            entity.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);
            entity.Property(c => c.Group).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(c => new { c.RestaurantId, c.Type, c.Name }).IsUnique();
        });

        modelBuilder.Entity<FinanceEmployee>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.FullName).IsRequired().HasMaxLength(120);
            entity.Property(e => e.JobTitle).HasMaxLength(80);
            entity.Property(e => e.Phone).HasMaxLength(30);
            entity.Property(e => e.BankAccount).HasMaxLength(60);
            entity.Property(e => e.MonthlySalary).HasPrecision(18, 2);
            entity.HasIndex(e => new { e.BranchId, e.UserId }).IsUnique().HasFilter("[UserId] IS NOT NULL");
            entity.HasOne<User>().WithMany()
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RecurringExpense>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Name).IsRequired().HasMaxLength(120);
            entity.Property(r => r.Party).HasMaxLength(120);
            entity.Property(r => r.Note).HasMaxLength(500);
            entity.Property(r => r.Amount).HasPrecision(18, 2);
            entity.Property(r => r.Frequency).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(r => new { r.BranchId, r.NextDueDate });
            entity.HasOne(r => r.Category).WithMany()
                .HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FinanceEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Reference).IsRequired().HasMaxLength(40);
            entity.Property(e => e.Type).HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Description).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Party).HasMaxLength(120);
            entity.Property(e => e.DocumentNumber).HasMaxLength(60);
            entity.Property(e => e.Note).HasMaxLength(500);
            entity.Property(e => e.VoidReason).HasMaxLength(300);
            entity.Property(e => e.PaymentMethod).HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Amount).HasPrecision(18, 2);
            entity.Property(e => e.BaseSalary).HasPrecision(18, 2);
            entity.Property(e => e.Bonus).HasPrecision(18, 2);
            entity.Property(e => e.Deduction).HasPrecision(18, 2);
            entity.HasIndex(e => new { e.BranchId, e.Reference }).IsUnique();
            entity.HasIndex(e => new { e.BranchId, e.EntryDate });
            entity.HasIndex(e => new { e.BranchId, e.PaidOn });
            // A double click or two managers at once can never pay the same salary month,
            // or record the same recurring bill, twice. Voiding frees the slot again.
            entity.HasIndex(e => new { e.EmployeeId, e.PayPeriod }).IsUnique()
                .HasFilter("[EmployeeId] IS NOT NULL AND [VoidedAt] IS NULL")
                .HasDatabaseName("IX_finance_entries_salary_once");
            entity.HasIndex(e => new { e.RecurringExpenseId, e.RecurringDueDate }).IsUnique()
                .HasFilter("[RecurringExpenseId] IS NOT NULL AND [VoidedAt] IS NULL")
                .HasDatabaseName("IX_finance_entries_recurring_once");
            entity.HasOne(e => e.Category).WithMany()
                .HasForeignKey(e => e.CategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Employee).WithMany()
                .HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.RecurringExpense).WithMany()
                .HasForeignKey(e => e.RecurringExpenseId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RestaurantTable>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(t => t.Number).IsRequired().HasMaxLength(20);
            // Only active tables compete for a number; deactivated tables stay for history
            // and no longer block reusing their number.
            entity.HasIndex(t => new { t.BranchId, t.Number }).IsUnique().HasFilter("[IsActive] = 1");
            entity.Property(t => t.Name).HasMaxLength(100);
            entity.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<DiningSession>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(s => s.OpenedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.HasOne(s => s.Table).WithMany(t => t.Sessions).HasForeignKey(s => s.TableId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(s => s.Waiter).WithMany().HasForeignKey(s => s.WaiterId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Bill>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(b => b.BillNumber).IsRequired().HasMaxLength(30);
            entity.HasIndex(b => new { b.BranchId, b.BillNumber }).IsUnique();
            entity.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(b => b.Subtotal).HasPrecision(10, 2);
            entity.Property(b => b.TaxTotal).HasPrecision(10, 2);
            entity.Property(b => b.DiscountAmount).HasPrecision(10, 2);
            entity.Property(b => b.TipAmount).HasPrecision(10, 2);
            entity.Property(b => b.GrandTotal).HasPrecision(10, 2);
            entity.HasOne(b => b.DiningSession).WithMany(s => s.Bills).HasForeignKey(b => b.DiningSessionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(b => b.RequestedBy).WithMany().HasForeignKey(b => b.RequestedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BillItem>(entity =>
        {
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(i => i.Description).IsRequired().HasMaxLength(200);
            entity.Property(i => i.UnitPrice).HasPrecision(10, 2);
            entity.Property(i => i.TaxRate).HasPrecision(5, 2);
            entity.Property(i => i.LineSubtotal).HasPrecision(10, 2);
            entity.Property(i => i.LineTax).HasPrecision(10, 2);
            entity.Property(i => i.LineTotal).HasPrecision(10, 2);
            entity.HasOne(i => i.Bill).WithMany(b => b.Items).HasForeignKey(i => i.BillId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(i => i.Order).WithMany().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(i => i.OrderItem).WithMany().HasForeignKey(i => i.OrderItemId).OnDelete(DeleteBehavior.NoAction);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // USER
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(u => u.FullName).IsRequired().HasMaxLength(120);
            entity.Property(u => u.Username).IsRequired().HasMaxLength(30);
            entity.HasIndex(u => u.Username).IsUnique();
            entity.Property(u => u.Phone).HasMaxLength(20);
            entity.HasIndex(u => u.RestaurantId);
            entity.HasIndex(u => u.BranchId);
            entity.HasOne(u => u.Restaurant)
                  .WithMany()
                  .HasForeignKey(u => u.RestaurantId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(u => u.Branch)
                  .WithMany()
                  .HasForeignKey(u => u.BranchId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.Property(u => u.Role)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(20);

            entity.Property(u => u.PinHash).HasMaxLength(255);
            entity.Property(u => u.PasswordHash).HasMaxLength(255);
            entity.Property(u => u.IsActive).HasDefaultValue(true);
            entity.Property(u => u.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.Property(u => u.RoleId).IsRequired(false);
            entity.HasOne(u => u.RoleEntity)
                  .WithMany(r => r.Users)
                  .HasForeignKey(u => u.RoleId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserShift>(entity =>
        {
            entity.ToTable("user_shifts");
            entity.HasKey(x => new { x.UserId, x.ShiftId });

            entity.HasOne(x => x.User)
                  .WithMany(u => u.ShiftAssignments)
                  .HasForeignKey(x => x.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Shift)
                  .WithMany(s => s.StaffAssignments)
                  .HasForeignKey(x => x.ShiftId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserBranch>(entity =>
        {
            entity.ToTable("user_branches");
            entity.HasKey(x => new { x.UserId, x.BranchId });

            entity.HasOne(x => x.User)
                  .WithMany(u => u.Branches)
                  .HasForeignKey(x => x.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Branch)
                  .WithMany()
                  .HasForeignKey(x => x.BranchId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // SHIFTS
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<Shift>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(s => s.Name).IsRequired().HasMaxLength(80);
            entity.HasIndex(s => new { s.BranchId, s.Name }).IsUnique();

            entity.Property(s => s.StartMinutes).IsRequired();
            entity.Property(s => s.EndMinutes).IsRequired();
            entity.Property(s => s.IsActive).HasDefaultValue(true);
            entity.Property(s => s.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        });

        modelBuilder.Entity<ShiftException>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(e => e.ShiftDate).IsRequired().HasColumnType("date");
            entity.Property(e => e.Kind).IsRequired().HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Note).HasMaxLength(300);
            entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasIndex(e => new { e.UserId, e.ShiftDate, e.ShiftId, e.Kind }).IsUnique();
            entity.HasIndex(e => e.ShiftDate);
            entity.HasIndex(e => e.ShiftId);

            entity.HasOne(e => e.User)
                  .WithMany(u => u.ShiftExceptions)
                  .HasForeignKey(e => e.UserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Shift)
                  .WithMany(s => s.Exceptions)
                  .HasForeignKey(e => e.ShiftId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // REFRESH TOKEN
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(t => t.TokenHash).IsRequired().HasMaxLength(255);
            entity.HasIndex(t => t.TokenHash).IsUnique();

            entity.Property(t => t.DeviceToken).HasMaxLength(255);
            entity.Property(t => t.RevokedReason).HasMaxLength(255);
            entity.Property(t => t.IsRevoked).HasDefaultValue(false);
            entity.Property(t => t.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(t => t.User)
                  .WithMany(u => u.RefreshTokens)
                  .HasForeignKey(t => t.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordResetRequest>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
            entity.Property(r => r.CodeHash).HasMaxLength(255);
            entity.Property(r => r.RequestedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasIndex(r => new { r.UserId, r.Status });
            entity.HasIndex(r => r.RequestedAt);

            entity.HasOne(r => r.User)
                  .WithMany()
                  .HasForeignKey(r => r.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.ApprovedBy)
                  .WithMany()
                  .HasForeignKey(r => r.ApprovedByUserId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // MENU CATEGORY
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<MenuCategory>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(c => c.Name).IsRequired().HasMaxLength(100);
            entity.Property(c => c.Description).HasMaxLength(500);
            entity.Property(c => c.Type)
                  .HasConversion<int>()
                  .HasDefaultValue(MenuCategoryType.Food)
                  .HasSentinel(MenuCategoryType.Food);
            entity.Property(c => c.IsActive).HasDefaultValue(true);
            entity.Property(c => c.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasIndex(c => c.ParentCategoryId);
            entity.HasIndex(c => c.Type);

            entity.HasOne(c => c.ParentCategory)
                  .WithMany(c => c.Children)
                  .HasForeignKey(c => c.ParentCategoryId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // MENU ITEM
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<MenuItem>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(m => m.Name).IsRequired().HasMaxLength(200);
            entity.Property(m => m.NameAm).HasMaxLength(200);
            entity.Property(m => m.UnitPrice).HasPrecision(10, 2);
            entity.Property(m => m.TaxRate).HasPrecision(5, 2);
            entity.Property(m => m.IsAvailable).HasDefaultValue(true);
            entity.Property(m => m.ImageUrl).HasMaxLength(500);
            entity.Property(m => m.FastingType).HasConversion<int>().HasDefaultValue(MenuItemFastingType.NotApplicable);
            entity.Property(m => m.AlcoholType).HasConversion<int>().HasDefaultValue(MenuItemAlcoholType.NotApplicable);
            entity.Property(m => m.Section).HasConversion<int>().HasDefaultValue(MenuSection.NotApplicable);
            entity.Property(m => m.DisplayOrder).HasDefaultValue(0);
            entity.Property(m => m.IsFeatured).HasDefaultValue(false);
            entity.Property(m => m.SKU).HasMaxLength(64);
            entity.Property(m => m.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasIndex(m => new { m.RestaurantId, m.SKU }).IsUnique().HasFilter("[SKU] IS NOT NULL");
            entity.HasIndex(m => m.FastingType);
            entity.HasIndex(m => m.AlcoholType);
            entity.HasIndex(m => m.Section);
            entity.HasIndex(m => new { m.CategoryId, m.DisplayOrder });

            entity.HasOne(m => m.Category)
                  .WithMany(c => c.MenuItems)
                  .HasForeignKey(m => m.CategoryId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // ORDER
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(o => o.OrderNumber).IsRequired().HasMaxLength(20);
            entity.HasIndex(o => new { o.BranchId, o.OrderNumber }).IsUnique();

            entity.Property(o => o.TableNumber).IsRequired().HasMaxLength(20);

            entity.Property(o => o.OrderType)
                  .HasConversion<string>()
                  .HasMaxLength(20)
                  .HasDefaultValue(Enums.Orders.OrderType.DineIn);

            entity.Property(o => o.TakeawayFee).HasPrecision(10, 2);

            entity.Property(o => o.OrderStatus)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(30);

            entity.Property(o => o.PaymentStatus)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(30);

            entity.Property(o => o.Subtotal).HasPrecision(10, 2);
            entity.Property(o => o.TaxTotal).HasPrecision(10, 2);
            entity.Property(o => o.TipAmount).HasPrecision(10, 2);
            entity.Property(o => o.GrandTotal).HasPrecision(10, 2);
            entity.Property(o => o.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            // Order → User (Waiter) — restricted delete
            entity.HasOne(o => o.Waiter)
                  .WithMany(u => u.Orders)
                  .HasForeignKey(o => o.WaiterId)
                  .OnDelete(DeleteBehavior.Restrict);

            // Self-referencing: Order → ParentOrder (replacement lineage)
            entity.HasOne(o => o.ParentOrder)
                  .WithMany(o => o.ReplacementOrders)
                  .HasForeignKey(o => o.ParentOrderId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(o => o.DiningSession)
                  .WithMany(s => s.Orders)
                  .HasForeignKey(o => o.DiningSessionId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // ORDER ITEM
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<CustomerOrder>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(o => o.Code).IsRequired().HasMaxLength(20);
            entity.Property(o => o.OrderType).IsRequired().HasConversion<string>().HasMaxLength(20);
            entity.Property(o => o.TableNumber).HasMaxLength(20);
            entity.Property(o => o.CustomerName).HasMaxLength(80);
            entity.Property(o => o.CustomerPhone).HasMaxLength(30);
            entity.Property(o => o.Notes).HasMaxLength(500);
            // Status doubles as a concurrency token so two staff members cannot
            // accept the same customer order twice.
            entity.Property(o => o.Status).IsRequired().HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            entity.Property(o => o.EstimatedTotal).HasPrecision(10, 2);
            entity.Property(o => o.RejectionReason).HasMaxLength(250);
            entity.Property(o => o.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.HasIndex(o => new { o.BranchId, o.Status, o.CreatedAt });
            entity.HasMany(o => o.Items).WithOne(i => i.CustomerOrder)
                .HasForeignKey(i => i.CustomerOrderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CustomerOrderItem>(entity =>
        {
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(i => i.MenuItemName).IsRequired().HasMaxLength(150);
            entity.Property(i => i.UnitPrice).HasPrecision(10, 2);
            entity.Property(i => i.Notes).HasMaxLength(500);
        });

        modelBuilder.Entity<TableBooking>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(b => b.Code).IsRequired().HasMaxLength(20);
            entity.Property(b => b.CustomerName).IsRequired().HasMaxLength(80);
            entity.Property(b => b.CustomerPhone).IsRequired().HasMaxLength(30);
            entity.Property(b => b.Notes).HasMaxLength(500);
            // Concurrency token so two staff members cannot handle the same request at once.
            entity.Property(b => b.Status).IsRequired().HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            entity.Property(b => b.TableNumber).HasMaxLength(20);
            entity.Property(b => b.StaffNote).HasMaxLength(250);
            entity.Property(b => b.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.HasIndex(b => new { b.BranchId, b.ReservedFor });
            entity.HasIndex(b => new { b.BranchId, b.Status });
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(oi => oi.Id);
            entity.Property(oi => oi.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(oi => oi.Quantity).IsRequired();
            entity.Property(oi => oi.UnitPrice).HasPrecision(10, 2);
            entity.Property(oi => oi.TaxRate).HasPrecision(5, 2);

            entity.Property(oi => oi.ItemStatus)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(20);

            entity.Property(oi => oi.PreparationStation)
                  .HasConversion<int>()
                  .HasDefaultValue(PreparationStation.Kitchen)
                  .HasSentinel(PreparationStation.Kitchen);

            entity.HasIndex(oi => oi.PreparationStation);

            entity.Property(oi => oi.IsAddOn).HasDefaultValue(false);

            entity.Property(oi => oi.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(oi => oi.Order)
                  .WithMany(o => o.OrderItems)
                  .HasForeignKey(oi => oi.OrderId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(oi => oi.MenuItem)
                  .WithMany(m => m.OrderItems)
                  .HasForeignKey(oi => oi.MenuItemId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // ORDER CANCELLATION
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<OrderCancellation>(entity =>
        {
            entity.HasKey(oc => oc.Id);
            entity.Property(oc => oc.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(oc => oc.ReasonCode)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(30);

            entity.Property(oc => oc.ReasonNote).HasMaxLength(1000);
            entity.Property(oc => oc.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            // → cancelled Order
            entity.HasOne(oc => oc.Order)
                  .WithMany(o => o.Cancellations)
                  .HasForeignKey(oc => oc.OrderId)
                  .OnDelete(DeleteBehavior.Restrict);

            // → optional OrderItem (partial cancellation)
            entity.HasOne(oc => oc.OrderItem)
                  .WithMany(oi => oi.Cancellations)
                  .HasForeignKey(oc => oc.OrderItemId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.NoAction);

            // → kitchen/manager who executed
            entity.HasOne(oc => oc.CancelledBy)
                  .WithMany(u => u.CancellationsExecuted)
                  .HasForeignKey(oc => oc.CancelledById)
                  .OnDelete(DeleteBehavior.Restrict);

            // → waiter who resolved
            entity.HasOne(oc => oc.ResolvedByWaiter)
                  .WithMany(u => u.CancellationsResolved)
                  .HasForeignKey(oc => oc.ResolvedByWaiterId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.NoAction);

            // → replacement order placed by waiter
            entity.HasOne(oc => oc.ReplacementOrder)
                  .WithMany()
                  .HasForeignKey(oc => oc.ReplacementOrderId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // PAYMENT
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(p => p.Method)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(20);

            entity.Property(p => p.Status)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(20);

            entity.Property(p => p.ArifpaySessionId).HasMaxLength(120);
            entity.Property(p => p.TxRef).HasMaxLength(120);
            entity.Property(p => p.CustomerPhone).HasMaxLength(20);

            entity.Property(p => p.BaseAmount).HasPrecision(10, 2);
            entity.Property(p => p.TipAmount).HasPrecision(10, 2);
            entity.Property(p => p.TotalAmount).HasPrecision(10, 2);
            entity.Property(p => p.AmountTendered).HasPrecision(10, 2);
            entity.Property(p => p.ChangeGiven).HasPrecision(10, 2);
            entity.Property(p => p.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.Property(p => p.VerificationStatus)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(20)
                  .HasDefaultValue(PaymentVerificationStatus.NotRequired);

            entity.Property(p => p.ReceiptUrl).HasMaxLength(500);
            entity.Property(p => p.ReceiptReference).HasMaxLength(120);
            entity.Property(p => p.AmountPaid).HasPrecision(10, 2);
            entity.Property(p => p.VerifiedAmount).HasPrecision(10, 2);
            entity.Property(p => p.VerifiedPayerName).HasMaxLength(120);
            entity.Property(p => p.VerifiedBank).HasMaxLength(40);
            entity.Property(p => p.VerifiedVia).HasMaxLength(40);
            entity.Property(p => p.VerificationNote).HasMaxLength(300);

            // A bank receipt may only settle one payment; transfers clone the reference
            // for audit, so uniqueness applies to settled records only.
            entity.HasIndex(p => new { p.BranchId, p.ReceiptReference })
                  .IsUnique()
                  .HasFilter("[ReceiptReference] IS NOT NULL AND [Status] = 'Paid'");

            entity.HasOne(p => p.Order)
                  .WithMany(o => o.Payments)
                  .HasForeignKey(p => p.OrderId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Bill)
                  .WithMany(b => b.Payments)
                  .HasForeignKey(p => p.BillId)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.InitiatedBy)
                  .WithMany(u => u.PaymentsInitiated)
                  .HasForeignKey(p => p.InitiatedById)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.VerifiedBy)
                  .WithMany()
                  .HasForeignKey(p => p.VerifiedById)
                  .IsRequired(false)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // WAITER TIP
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<WaiterTip>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(t => t.TipAmount).HasPrecision(10, 2);

            entity.Property(t => t.PayoutStatus)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(20);

            entity.Property(t => t.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            // 1:1 with Payment
            entity.HasOne(t => t.Payment)
                  .WithOne(p => p.WaiterTip)
                  .HasForeignKey<WaiterTip>(t => t.PaymentId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Waiter)
                  .WithMany(u => u.WaiterTips)
                  .HasForeignKey(t => t.WaiterId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Order)
                  .WithMany()
                  .HasForeignKey(t => t.OrderId)
                  .OnDelete(DeleteBehavior.NoAction);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // ROLE
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(r => r.Name).IsRequired().HasMaxLength(100);
            entity.HasIndex(r => r.Name).IsUnique();

            entity.Property(r => r.Description).HasMaxLength(500);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // PERMISSION
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasDefaultValueSql("NEWSEQUENTIALID()");

            entity.Property(p => p.Name).IsRequired().HasMaxLength(150);
            entity.HasIndex(p => p.Name).IsUnique();

            entity.Property(p => p.Description).HasMaxLength(500);
        });

        // ═══════════════════════════════════════════════════════════════════════
        // ROLE PERMISSION
        // ═══════════════════════════════════════════════════════════════════════
        modelBuilder.Entity<RestaurantRole>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => new { r.RestaurantId, r.RoleId }).IsUnique();
            entity.HasOne(r => r.Role)
                  .WithMany()
                  .HasForeignKey(r => r.RoleId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RestaurantRolePermission>(entity =>
        {
            entity.HasKey(p => new { p.RestaurantRoleId, p.PermissionId });
            entity.HasOne(p => p.RestaurantRole)
                  .WithMany(r => r.Permissions)
                  .HasForeignKey(p => p.RestaurantRoleId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(p => p.Permission)
                  .WithMany()
                  .HasForeignKey(p => p.PermissionId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.HasKey(rp => new { rp.RoleId, rp.PermissionId });

            entity.HasOne(rp => rp.Role)
                  .WithMany(r => r.RolePermissions)
                  .HasForeignKey(rp => rp.RoleId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(rp => rp.Permission)
                  .WithMany(p => p.RolePermissions)
                  .HasForeignKey(rp => rp.PermissionId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BillAudit>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(a => a.Action).IsRequired().HasMaxLength(100);
            entity.Property(a => a.Details).HasMaxLength(1000);
        });

        ApplyTenantDeleteBehavior(modelBuilder);
        ApplyTenantFilters(modelBuilder);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // TENANT ISOLATION
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Tenant roots must never cascade-delete operational data. Without this,
    /// tables reachable by two routes (for example user_shifts) produce SQL Server
    /// multiple-cascade-path errors.
    /// </summary>
    private static void ApplyTenantDeleteBehavior(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clr = entityType.ClrType;

            if (typeof(IBranchScoped).IsAssignableFrom(clr) && clr != typeof(Branch))
            {
                modelBuilder.Entity(clr)
                    .HasOne(typeof(Branch), nameof(BranchScopedEntity.Branch))
                    .WithMany()
                    .HasForeignKey(nameof(IBranchScoped.BranchId))
                    .OnDelete(DeleteBehavior.Restrict);
            }

            // Branch and RestaurantPhoto already configure their restaurant FK explicitly.
            if (typeof(IRestaurantScoped).IsAssignableFrom(clr) &&
                clr != typeof(Restaurant) &&
                clr != typeof(Branch) &&
                clr != typeof(RestaurantPhoto))
            {
                modelBuilder.Entity(clr)
                    .HasOne(typeof(Restaurant), nameof(RestaurantScopedEntity.Restaurant))
                    .WithMany()
                    .HasForeignKey(nameof(IRestaurantScoped.RestaurantId))
                    .OnDelete(DeleteBehavior.Restrict);
            }
        }
    }

    private void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clr = entityType.ClrType;

            if (clr == typeof(Restaurant))
            {
                var parameter = Expression.Parameter(clr, "e");
                var body = Expression.OrElse(
                    ContextFlag(nameof(TenantFiltersDisabled)),
                    Expression.Equal(
                        Expression.Property(parameter, nameof(Restaurant.Id)),
                        ContextFlag(nameof(TenantRestaurantId))));
                modelBuilder.Entity(clr).HasQueryFilter(Expression.Lambda(body, parameter));
                continue;
            }

            if (clr == typeof(User))
            {
                var parameter = Expression.Parameter(clr, "e");
                var restaurantId = Expression.Property(parameter, nameof(User.RestaurantId));
                var body = Expression.OrElse(
                    ContextFlag(nameof(TenantFiltersDisabled)),
                    Expression.AndAlso(
                        Expression.Property(restaurantId, nameof(Nullable<Guid>.HasValue)),
                        Expression.Equal(
                            Expression.Property(restaurantId, nameof(Nullable<Guid>.Value)),
                            ContextFlag(nameof(TenantRestaurantId)))));
                modelBuilder.Entity(clr).HasQueryFilter(Expression.Lambda(body, parameter));
                continue;
            }

            if (typeof(IBranchScoped).IsAssignableFrom(clr))
            {
                var parameter = Expression.Parameter(clr, "e");
                var body = Expression.OrElse(
                    ContextFlag(nameof(TenantFiltersDisabled)),
                    Expression.Equal(
                        Expression.Property(parameter, nameof(IBranchScoped.BranchId)),
                        ContextFlag(nameof(TenantBranchId))));
                modelBuilder.Entity(clr).HasQueryFilter(Expression.Lambda(body, parameter));
                continue;
            }

            if (typeof(IRestaurantScoped).IsAssignableFrom(clr))
            {
                var parameter = Expression.Parameter(clr, "e");
                var body = Expression.OrElse(
                    ContextFlag(nameof(TenantFiltersDisabled)),
                    Expression.Equal(
                        Expression.Property(parameter, nameof(IRestaurantScoped.RestaurantId)),
                        ContextFlag(nameof(TenantRestaurantId))));
                modelBuilder.Entity(clr).HasQueryFilter(Expression.Lambda(body, parameter));
            }
        }
    }

    private Expression ContextFlag(string property) =>
        Expression.Property(Expression.Constant(this), property);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTenantStamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ApplyTenantStamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyTenantStamps()
    {
        if (_tenant is null || !_tenant.HasTenant)
            return;

        foreach (var entry in ChangeTracker.Entries().Where(e => e.State == EntityState.Added))
        {
            if (entry.Entity is IBranchScoped branchScoped && branchScoped.BranchId == Guid.Empty)
            {
                if (_tenant.BranchId == Guid.Empty)
                    throw new InvalidOperationException("A branch must be selected before saving branch-owned data.");
                branchScoped.BranchId = _tenant.BranchId;
            }

            if (entry.Entity is IRestaurantScoped restaurantScoped && restaurantScoped.RestaurantId == Guid.Empty)
            {
                restaurantScoped.RestaurantId = _tenant.RestaurantId;
            }

            if (entry.Entity is User user)
            {
                user.RestaurantId ??= _tenant.RestaurantId;
                if (user.BranchId is null && _tenant.BranchId != Guid.Empty)
                    user.BranchId = _tenant.BranchId;
            }
        }
    }
}

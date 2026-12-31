namespace RestaurantManagement.Infrustructure.Common.Constants;

public static class Permissions
{
    public const string UsersView = "users.view";
    public const string UsersCreate = "users.create";
    public const string UsersUpdate = "users.update";
    public const string UsersManageStatus = "users.status.manage";
    public const string RolesManage = "roles.manage";

    public const string ShiftsView = "shifts.view";
    public const string ShiftsManage = "shifts.manage";
    public const string ShiftsConfigure = "shifts.configure";

    public const string MenuView = "menu.view";
    public const string CategoriesManage = "menu.categories.manage";
    public const string ItemsManage = "menu.items.manage";
    public const string AvailabilityManage = "menu.availability.manage";

    public const string OrdersView = "orders.view";
    public const string OrdersCreate = "orders.create";
    public const string OrdersAddItems = "orders.items.add";
    public const string OrdersReorder = "orders.reorder";
    public const string OrdersServe = "orders.serve";

    public const string KitchenView = "kitchen.view";
    public const string KitchenUpdate = "kitchen.update";
    public const string KitchenCancel = "kitchen.cancel";

    public const string BarView = "bar.view";
    public const string BarUpdate = "bar.update";
    public const string BarCancel = "bar.cancel";

    public const string PaymentsInitiate = "payments.initiate";
    public const string PaymentsView = "payments.view";
    public const string PaymentsRetract = "payments.retract";
    public const string TipsView = "tips.view";
    public const string TipsViewAll = "tips.view_all";

    public const string ReportsView = "reports.view";

    public const string SettingsView = "settings.view";
    public const string SettingsManage = "settings.manage";

    /// <summary>Change the bank/Telebirr accounts payments are verified against. Owner-only by default.</summary>
    public const string SettingsPaymentsManage = "settings.payments.manage";

    /// <summary>Read the audit log (Owner and Manager by default).</summary>
    public const string AuditView = "audit.view";

    /// <summary>Resolve issues reported by staff (Owner and Manager by default).</summary>
    public const string IssuesResolve = "issues.resolve";

    /// <summary>SuperAdmin-only toggle for inventory module configuration.</summary>
    public const string SettingsInventoryManage = "settings.inventory.manage";

    /// <summary>Permissions only the SuperAdmin may hold; never granted to Owner or staff roles.</summary>
    public static readonly IReadOnlySet<string> SuperAdminOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        SettingsInventoryManage
    };

    public const string InventoryView = "inventory.view";
    public const string InventoryItemsManage = "inventory.items.manage";
    public const string InventoryPurchase = "inventory.purchase";
    public const string InventoryTransfer = "inventory.transfer";
    public const string InventoryRecipesManage = "inventory.recipes.manage";
    public const string InventoryWaste = "inventory.waste";
    public const string InventoryAdjust = "inventory.adjust";
    public const string InventoryApprove = "inventory.approve";
    public const string InventoryReports = "inventory.reports";

    /// <summary>View menu item profit and margin. Owner by default; grant explicitly to other roles.</summary>
    public const string InventoryMarginView = "inventory.margin.view";

    /// <summary>See expenses and other income (salaries stay hidden without finance.payroll).</summary>
    public const string FinanceView = "finance.view";

    /// <summary>Record, correct, settle and void expenses and other income.</summary>
    public const string FinanceRecord = "finance.record";

    /// <summary>Set up categories, recurring expenses and report rules. Owner by default.</summary>
    public const string FinanceConfigure = "finance.configure";

    /// <summary>See and pay salaries. Owner by default.</summary>
    public const string FinancePayroll = "finance.payroll";

    /// <summary>See the profit report. Owner by default; grant explicitly to other roles.</summary>
    public const string FinanceReports = "finance.reports";

    public const string TablesView = "tables.view";
    public const string TablesManage = "tables.manage";
    public const string BillsGenerate = "bills.generate";
    public const string BillsDiscount = "bills.discount";
    public const string BillsReopen = "bills.reopen";
}

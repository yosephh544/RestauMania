using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Identity;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Configuration;

using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Implementation.Services.Payment;

namespace RestaurantManagement.Api.Extensions;

public static class DatabaseSeeder
{
    private static readonly Guid BootstrapAdminId = Guid.Parse("b4b4f0d8-0d10-4a9c-9e77-0fcd6cda1001");

    private static readonly (string Code, string Name, string Kind, string? ProbeUrl, bool IsIntegrated, bool IsAvailable)[] PaymentProviders =
    [
        (WireFormat.BankCbe, "CBE", PaymentProviderKind.Bank, "https://mbreciept.cbe.com.et/{reference}", true, true),
        ("BOA", "BOA", PaymentProviderKind.Bank, null, true, true),
        ("DASHEN", "Dashen", PaymentProviderKind.Bank, null, true, true),
        ("AWASH", "Awash", PaymentProviderKind.Bank, null, true, true),
        ("ZEMEN", "Zemen", PaymentProviderKind.Bank, null, true, true),
        ("CBE_BIRR", "CBE Birr", PaymentProviderKind.Wallet, null, true, true),
        ("SIINQEE", "Siinqee", PaymentProviderKind.Wallet, null, true, true),
        ("EBIRR", "eBirr", PaymentProviderKind.Wallet, null, true, true),
        ("WEGAGEN", "Wegagen", PaymentProviderKind.Bank, null, true, true),
        ("KAAFI", "KAAFI", PaymentProviderKind.Bank, null, true, true),
        ("ABAY", "Abay", PaymentProviderKind.Bank, null, true, true),
        ("AMHARA", "Amhara", PaymentProviderKind.Bank, null, true, true),
        ("BUNNA", "Bunna", PaymentProviderKind.Bank, null, true, true),
        ("ZAMZAM", "ZamZam", PaymentProviderKind.Bank, null, true, true),
        ("HIJRA", "Hijra", PaymentProviderKind.Bank, null, true, true),
        (WireFormat.BankTelebirr, "Telebirr", PaymentProviderKind.Wallet, "https://transactioninfo.ethiotelecom.et/receipt/{reference}", true, true),
        (WireFormat.BankArifPay, "ArifPay", PaymentProviderKind.Gateway, "https://checkout.arifpay.net/", true, true),
        ("SKYPAY", "SkyPay", PaymentProviderKind.Gateway, null, false, false)
    ];

    // Inventory is handled by the Owner and Manager only until a dedicated
    // store-manager role exists, so no other role may keep these grants.
    private static readonly string[] InventoryPermissions =
    [
        Permissions.InventoryView,
        Permissions.InventoryItemsManage,
        Permissions.InventoryPurchase,
        Permissions.InventoryTransfer,
        Permissions.InventoryRecipesManage,
        Permissions.InventoryWaste,
        Permissions.InventoryAdjust,
        Permissions.InventoryApprove,
        Permissions.InventoryReports
    ];

    public static async Task SeedAsync(
        IServiceProvider services,
        string superAdminUsername,
        string superAdminPassword,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(superAdminUsername);
        ArgumentException.ThrowIfNullOrWhiteSpace(superAdminPassword);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseSeeder");
        await db.Database.MigrateAsync(ct);

        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        tenant.BypassFilters = true;

        await EnsurePaymentProvidersAsync(db, ct);

        var permissionNames = typeof(Permissions).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Select(f => f.GetValue(null) as string)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Cast<string>()
            .Distinct()
            .ToList();

        foreach (var name in permissionNames)
        {
            if (!await db.Permissions.AnyAsync(p => p.Name == name, ct))
                db.Permissions.Add(new Permission { Id = Guid.NewGuid(), Name = name, Description = name });
        }
        await db.SaveChangesAsync(ct);

        var permissions = await db.Permissions.ToDictionaryAsync(p => p.Name, p => p.Id, ct);

        foreach (var roleName in new[] { Roles.SuperAdmin, Roles.Owner,  Roles.Manager , Roles.Cashier, Roles.Waiter, Roles.Kitchen, Roles.Bartender, Roles.Storekeeper })
        {
            if (!await db.Roles.AnyAsync(r => r.Name == roleName, ct))
                db.Roles.Add(new Role { Id = Guid.NewGuid(), Name = roleName, Description = $"{roleName} role", IsActive = true });
        }
        await db.SaveChangesAsync(ct);

        var roles = await db.Roles.ToDictionaryAsync(r => r.Name, r => r, ct);

        // SuperAdmin and Owner are kept in sync with every permission. Platform-wide actions
        // are limited by role, not by permission. Other roles get any baseline
        // grants they are missing (so existing databases pick up new capabilities);
        // extra grants made through the roles API are preserved.
        AssignRolePermissions(roles[Roles.SuperAdmin], permissionNames, permissions, db);
        AssignRolePermissions(roles[Roles.Owner], permissionNames, permissions, db);

        await EnsureRolePermissionsAsync(roles[Roles.Manager], new[]
        {
            Permissions.UsersView, Permissions.UsersCreate, Permissions.UsersUpdate, Permissions.UsersManageStatus,
            Permissions.ShiftsView, Permissions.ShiftsManage,
            Permissions.MenuView, Permissions.CategoriesManage, Permissions.ItemsManage, Permissions.AvailabilityManage,
            Permissions.OrdersView, Permissions.OrdersCreate, Permissions.OrdersAddItems, Permissions.OrdersReorder, Permissions.OrdersServe,
            Permissions.KitchenView, Permissions.KitchenUpdate, Permissions.KitchenCancel,
            Permissions.BarView,
            Permissions.PaymentsInitiate, Permissions.PaymentsView, Permissions.PaymentsRetract,
            Permissions.TipsView, Permissions.TipsViewAll,
            Permissions.ReportsView,
            Permissions.TablesView, Permissions.TablesManage, Permissions.BillsGenerate, Permissions.BillsReopen,
            Permissions.BillsDiscount,
            Permissions.SettingsView, Permissions.SettingsManage,
            Permissions.AuditView, Permissions.IssuesResolve,
            Permissions.InventoryView, Permissions.InventoryItemsManage, Permissions.InventoryPurchase,
            Permissions.InventoryTransfer, Permissions.InventoryRecipesManage, Permissions.InventoryWaste,
            Permissions.InventoryAdjust, Permissions.InventoryApprove, Permissions.InventoryReports,
            Permissions.FinanceView, Permissions.FinanceRecord
        }, permissions, db, ct);

        await EnsureRolePermissionsAsync(roles[Roles.Cashier], new[]
        {
            Permissions.MenuView,
            Permissions.OrdersView, Permissions.OrdersCreate, Permissions.OrdersAddItems, Permissions.OrdersServe,
            Permissions.PaymentsInitiate, Permissions.PaymentsView, Permissions.PaymentsRetract,
            Permissions.ReportsView,
            Permissions.TablesView, Permissions.TablesManage, Permissions.BillsGenerate, Permissions.BillsReopen
        }, permissions, db, ct);

        await EnsureRolePermissionsAsync(roles[Roles.Waiter], new[]
        {
            Permissions.MenuView, Permissions.OrdersView, Permissions.OrdersCreate, Permissions.OrdersAddItems,
            Permissions.OrdersReorder, Permissions.OrdersServe, Permissions.PaymentsInitiate, Permissions.PaymentsView, Permissions.TipsView,
            Permissions.TablesView, Permissions.BillsGenerate
        }, permissions, db, ct);

        await EnsureRolePermissionsAsync(roles[Roles.Kitchen], new[]
        {
            Permissions.MenuView, Permissions.AvailabilityManage, Permissions.KitchenView, Permissions.KitchenUpdate, Permissions.KitchenCancel
        }, permissions, db, ct);

        await EnsureRolePermissionsAsync(roles[Roles.Bartender], new[]
        {
            Permissions.MenuView, Permissions.AvailabilityManage, Permissions.BarView, Permissions.BarUpdate, Permissions.BarCancel
        }, permissions, db, ct);

        await EnsureRolePermissionsAsync(roles[Roles.Storekeeper], new[]
        {
            Permissions.MenuView
        }, permissions, db, ct);

        // Strip legacy inventory grants from operational roles (inventory is
        // Owner/Manager only for now). Ensure* above only adds, so revoke here.
        await RevokeRolePermissionsAsync(roles[Roles.Kitchen], InventoryPermissions, permissions, db, ct);
        await RevokeRolePermissionsAsync(roles[Roles.Bartender], InventoryPermissions, permissions, db, ct);
        await RevokeRolePermissionsAsync(roles[Roles.Storekeeper], InventoryPermissions, permissions, db, ct);

        await db.SaveChangesAsync(ct);

        var superAdminRole = roles[Roles.SuperAdmin];

        // Guarantee one administrator. Owners are deliberately never promoted: the
        // SuperAdmin is a separate bootstrap account so restaurant Owners cannot see
        // or change SuperAdmin-only settings.
        var superAdminExists = await db.Users.AnyAsync(
            u => u.RoleId == superAdminRole.Id || u.Role == UserRole.SuperAdmin, ct);

        if (!superAdminExists)
        {
            var username = superAdminUsername.Trim().ToLowerInvariant();
            var account = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);

            if (account is null)
            {
                // Keep the historical deterministic id on fresh databases, but
                // never insert over an orphaned row that already occupies it.
                var adminId = await db.Users.AnyAsync(u => u.Id == BootstrapAdminId, ct)
                    ? Guid.NewGuid()
                    : BootstrapAdminId;

                account = new User
                {
                    Id = adminId,
                    FullName = "Super Admin",
                    Username = username,
                    Role = UserRole.SuperAdmin,
                    RoleId = superAdminRole.Id,
                    RoleEntity = superAdminRole,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                db.Users.Add(account);
            }
            else
            {
                // Never promote an existing restaurant account: anyone who managed to
                // create a user with this name would otherwise become platform admin.
                throw new InvalidOperationException(
                    $"Cannot create the bootstrap SuperAdmin: the username '{username}' is already taken. " +
                    "Set superAdminUsername in Program.cs to an unused name and restart.");
            }

            account.PasswordHash = CredentialHasher.Hash(superAdminPassword);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Created the first SuperAdmin {Username}.", username);
        }

        // The platform SuperAdmin is deliberately tenant-free. Older deployments
        // attached every user to the default tenant, so detach administrators that
        // were captured by the backfill.
        var capturedAdmins = await db.Users
            .IgnoreQueryFilters()
            .Where(u => (u.RestaurantId != null || u.BranchId != null) &&
                (u.RoleEntity != null
                    ? u.RoleEntity.Name == Roles.SuperAdmin
                    : u.Role == UserRole.SuperAdmin))
            .ToListAsync(ct);

        foreach (var admin in capturedAdmins)
        {
            admin.RestaurantId = null;
            admin.BranchId = null;
            admin.UpdatedAt = DateTime.UtcNow;
        }

        var restaurant = await db.Restaurants
            .IgnoreQueryFilters()
            .OrderBy(r => r.CreatedAt)
            .FirstOrDefaultAsync(ct);
        var branch = restaurant is null
            ? null
            : await db.Branches
                .IgnoreQueryFilters()
                .Where(b => b.RestaurantId == restaurant.Id)
                .OrderBy(b => b.CreatedAt)
                .FirstOrDefaultAsync(ct);

        var tenantless = await db.Users
            .IgnoreQueryFilters()
            .Where(u => u.RestaurantId == null &&
                (u.RoleEntity != null
                    ? u.RoleEntity.Name != Roles.SuperAdmin
                    : u.Role != UserRole.SuperAdmin))
            .ToListAsync(ct);

        foreach (var user in tenantless)
        {
            if (restaurant is not null)
                user.RestaurantId = restaurant.Id;
            if (branch is not null)
                user.BranchId ??= branch.Id;
            if (restaurant is not null || branch is not null)
                user.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsurePaymentProvidersAsync(RestaurantDbContext db, CancellationToken ct)
    {
        var existing = await db.PaymentProviderSettings.ToDictionaryAsync(provider => provider.Code, ct);
        var now = DateTime.UtcNow;

        for (var index = 0; index < PaymentProviders.Length; index++)
        {
            var seed = PaymentProviders[index];
            var sortOrder = (index + 1) * 10;
            if (!existing.TryGetValue(seed.Code, out var provider))
            {
                db.PaymentProviderSettings.Add(new PaymentProviderSetting
                {
                    Code = seed.Code,
                    Name = seed.Name,
                    Kind = seed.Kind,
                    ProbeUrl = seed.ProbeUrl,
                    IsIntegrated = seed.IsIntegrated,
                    IsAvailable = seed.IsIntegrated && seed.IsAvailable,
                    SortOrder = sortOrder,
                    UpdatedAt = now
                });
                continue;
            }

            var wasIntegrated = provider.IsIntegrated;
            var changed = provider.Name != seed.Name ||
                provider.Kind != seed.Kind ||
                provider.ProbeUrl != seed.ProbeUrl ||
                provider.IsIntegrated != seed.IsIntegrated ||
                provider.SortOrder != sortOrder ||
                (!seed.IsIntegrated && provider.IsAvailable);
            if (!changed)
                continue;

            provider.Name = seed.Name;
            provider.Kind = seed.Kind;
            provider.ProbeUrl = seed.ProbeUrl;
            provider.IsIntegrated = seed.IsIntegrated;
            provider.SortOrder = sortOrder;
            // CBE, Telebirr and ArifPay worked before IsIntegrated existed, so keep what the admin chose for them.
            if (!wasIntegrated && seed.IsIntegrated && ChekiBankCodes.TryGetApiCode(seed.Code, out _))
                provider.IsAvailable = seed.IsAvailable;
            if (!seed.IsIntegrated)
                provider.IsAvailable = false;
            provider.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsureRolePermissionsAsync(
        Role role,
        IEnumerable<string> permissionNames,
        IReadOnlyDictionary<string, Guid> permissions,
        RestaurantDbContext db,
        CancellationToken ct)
    {
        var existingIds = await db.RolePermissions
            .Where(rp => rp.RoleId == role.Id)
            .Select(rp => rp.PermissionId)
            .ToHashSetAsync(ct);

        foreach (var permissionName in permissionNames.Distinct())
        {
            var permissionId = permissions[permissionName];
            if (!existingIds.Add(permissionId))
                continue;

            db.RolePermissions.Add(new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permissionId
            });
        }
    }

    private static async Task RevokeRolePermissionsAsync(
        Role role,
        IEnumerable<string> permissionNames,
        IReadOnlyDictionary<string, Guid> permissions,
        RestaurantDbContext db,
        CancellationToken ct)
    {
        var ids = permissionNames
            .Distinct()
            .Where(permissions.ContainsKey)
            .Select(name => permissions[name])
            .ToHashSet();

        if (ids.Count == 0)
            return;

        var stale = await db.RolePermissions
            .Where(rp => rp.RoleId == role.Id && ids.Contains(rp.PermissionId))
            .ToListAsync(ct);

        if (stale.Count > 0)
            db.RolePermissions.RemoveRange(stale);

        // Only the platform defaults lose these grants. A restaurant's own copy of the role is
        // what its owner chose in Role permissions, so it must survive a restart.
    }

    private static void AssignRolePermissions(
        Role role,
        IEnumerable<string> permissionNames,
        IReadOnlyDictionary<string, Guid> permissions,
        RestaurantDbContext db)
    {
        var desiredIds = permissionNames
            .Distinct()
            .Select(name => permissions[name])
            .ToHashSet();

        var existing = db.RolePermissions.Where(rp => rp.RoleId == role.Id).ToList();

        // Revoke permissions that are no longer part of the role's definition.
        foreach (var stale in existing.Where(rp => !desiredIds.Contains(rp.PermissionId)))
            db.RolePermissions.Remove(stale);

        var existingIds = existing.Select(rp => rp.PermissionId).ToHashSet();
        foreach (var permissionId in desiredIds.Where(id => !existingIds.Contains(id)))
        {
            db.RolePermissions.Add(new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permissionId
            });
        }
    }
}

using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Identity;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Models.Tenancy;

using RestaurantManagement.Implementation.Services.Common;

namespace RestaurantManagement.Api.Extensions;

public static class DatabaseSeeder
{
    private static readonly Guid BootstrapAdminId = Guid.Parse("b4b4f0d8-0d10-4a9c-9e77-0fcd6cda1001");
    private static readonly Guid DefaultRestaurantId = Guid.Parse("6a3e9f70-2f4c-4c6e-9a4b-0c1d2e3f4a01");
    private static readonly Guid DefaultBranchId = Guid.Parse("6a3e9f70-2f4c-4c6e-9a4b-0c1d2e3f4a02");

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

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseSeeder");
        await db.Database.MigrateAsync(ct);

        var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>();
        tenant.BypassFilters = true;

        // Every deployment starts with one tenant and one branch. Existing rows are
        // backfilled by the tenancy migration before this runs.
        var restaurant = await db.Restaurants
            .IgnoreQueryFilters()
            .OrderBy(r => r.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (restaurant is null)
        {
            restaurant = new Restaurant
            {
                Id = DefaultRestaurantId,
                Name = "Majete Corner",
                Slug = "majete-corner",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.Restaurants.Add(restaurant);
            await db.SaveChangesAsync(ct);
        }

        var branch = await db.Branches
            .IgnoreQueryFilters()
            .Where(b => b.RestaurantId == restaurant.Id)
            .OrderBy(b => b.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (branch is null)
        {
            branch = new Branch
            {
                Id = DefaultBranchId,
                RestaurantId = restaurant.Id,
                Name = "Main Branch",
                Code = InventoryLocationCode.Main.ToCode(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync(ct);
        }

        tenant.Set(restaurant.Id, branch.Id, true);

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

        // SuperAdmin is kept in sync with every permission. Owner receives everything
        // except permissions reserved for the SuperAdmin. Other roles get any baseline
        // grants they are missing (so existing databases pick up new capabilities);
        // extra grants made through the roles API are preserved.
        AssignRolePermissions(roles[Roles.SuperAdmin], permissionNames, permissions, db);
        AssignRolePermissions(
            roles[Roles.Owner],
            permissionNames.Where(name => !Permissions.SuperAdminOnly.Contains(name)),
            permissions,
            db);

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
            Permissions.InventoryAdjust, Permissions.InventoryApprove, Permissions.InventoryReports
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

        var morningShift = await EnsureShiftAsync(db, "Morning", 7 * 60, 15 * 60, ct);
        await EnsureShiftAsync(db, "Afternoon", 15 * 60, 21 * 60, ct);
        await EnsureShiftAsync(db, "Late Night", 21 * 60, 3 * 60, ct);

        if (!await db.RestaurantSettings.AnyAsync(ct))
        {
            db.RestaurantSettings.Add(new RestaurantSettings
            {
                Id = Guid.NewGuid(),
                BranchId = branch.Id,
                RestaurantName = restaurant.Name,
                BranchName = branch.Name,
                TaxRate = 15m,
                PricesIncludeTax = false,
                ServiceCharge = 0m,
                TipPresetsCsv = "0,10,15,20",
                CashEnabled = true,
                QrEnabled = true,
                PhonePayEnabled = true
            });
            await db.SaveChangesAsync(ct);
        }

        await EnsureInventoryCatalogueAsync(db, ct);
        await EnsurePaymentProvidersAsync(db, ct);

        var superAdminRole = roles[Roles.SuperAdmin];

        // Guarantee one administrator. Owners are deliberately never promoted: the
        // SuperAdmin is a separate bootstrap account so restaurant Owners cannot see
        // or change SuperAdmin-only settings.
        var superAdminExists = await db.Users.AnyAsync(
            u => u.RoleId == superAdminRole.Id || u.Role == UserRole.SuperAdmin, ct);

        if (!superAdminExists)
        {
            var configuredPassword = configuration["SuperAdmin:BootstrapPassword"]?.Trim();
            var configuredUsername = configuration["SuperAdmin:Username"];
            var username = (string.IsNullOrWhiteSpace(configuredUsername) ? "superadmin" : configuredUsername).Trim().ToLowerInvariant();
            var account = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);
            var generatedPassword = string.IsNullOrWhiteSpace(configuredPassword)
                ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(18))
                : null;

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
                    "Set SuperAdmin:Username to an unused name and restart.");
            }

            account.PasswordHash = CredentialHasher.Hash(configuredPassword ?? generatedPassword!);
            await db.SaveChangesAsync(ct);

            if (generatedPassword is not null)
            {
                // Never write the password to the log (logs are shipped and kept). Put it in a
                // file only the service account can read, and tell the operator where it is.
                var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
                var path = WriteBootstrapSecret(environment.ContentRootPath, username, generatedPassword);
                logger.LogWarning(
                    "Created bootstrap SuperAdmin {Username}. The temporary password is in {Path}. " +
                    "Sign in, change it, then delete that file.",
                    username, path);
            }
            else
                logger.LogInformation("Bootstrapped SuperAdmin {Username} from configuration.", username);
        }

        // Existing floor staff predate shift gating. Give them the Morning shift
        // so nobody is locked out; administrators correct afternoon staff afterwards.
        var unassigned = await db.Users
            .Include(u => u.RoleEntity)
            .Where(u => !db.UserShifts.Any(us => us.UserId == u.Id))
            .ToListAsync(ct);

        foreach (var user in unassigned)
        {
            var roleName = user.RoleEntity?.Name ?? user.Role.ToString();
            if (string.Equals(roleName, Roles.Owner, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(roleName, Roles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
                continue;

            db.UserShifts.Add(new UserShift { UserId = user.Id, ShiftId = morningShift.Id });
            user.UpdatedAt = DateTime.UtcNow;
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

        var tenantless = await db.Users
            .IgnoreQueryFilters()
            .Where(u => u.RestaurantId == null &&
                (u.RoleEntity != null
                    ? u.RoleEntity.Name != Roles.SuperAdmin
                    : u.Role != UserRole.SuperAdmin))
            .ToListAsync(ct);

        foreach (var user in tenantless)
        {
            user.RestaurantId = restaurant.Id;
            user.BranchId ??= branch.Id;
            user.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }

    private static string WriteBootstrapSecret(string contentRoot, string username, string password)
    {
        var directory = Path.Combine(contentRoot, "App_Data");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "bootstrap-superadmin.txt");
        File.WriteAllText(path, $"username: {username}{Environment.NewLine}password: {password}{Environment.NewLine}");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return path;
    }

    private static async Task EnsureInventoryCatalogueAsync(RestaurantDbContext db, CancellationToken ct)    {
        if (!await db.UnitsOfMeasure.AnyAsync(ct))
        {
            db.UnitsOfMeasure.AddRange(
                new UnitOfMeasure { Id = Guid.NewGuid(), Code = "KG", Name = "Kilogram", NameAm = "ኪሎግራም", Kind = UnitKind.Weight, DisplayOrder = 10, IsActive = true },
                new UnitOfMeasure { Id = Guid.NewGuid(), Code = "G", Name = "Gram", NameAm = "ግራም", Kind = UnitKind.Weight, DisplayOrder = 20, IsActive = true },
                new UnitOfMeasure { Id = Guid.NewGuid(), Code = "L", Name = "Litre", NameAm = "ሊትር", Kind = UnitKind.Volume, DisplayOrder = 30, IsActive = true },
                new UnitOfMeasure { Id = Guid.NewGuid(), Code = "ML", Name = "Millilitre", NameAm = "ሚሊሊትር", Kind = UnitKind.Volume, DisplayOrder = 40, IsActive = true },
                new UnitOfMeasure { Id = Guid.NewGuid(), Code = "PIECE", Name = "Piece", NameAm = "ቁራጭ", Kind = UnitKind.Count, DisplayOrder = 50, IsActive = true },
                new UnitOfMeasure { Id = Guid.NewGuid(), Code = "BOTTLE", Name = "Bottle", NameAm = "ጠርሙስ", Kind = UnitKind.Count, DisplayOrder = 60, IsActive = true },
                new UnitOfMeasure { Id = Guid.NewGuid(), Code = "PACKET", Name = "Packet", NameAm = "ፓኬት", Kind = UnitKind.Count, DisplayOrder = 70, IsActive = true });
        }

        if (!await db.InventoryLocations.AnyAsync(ct))
        {
            db.InventoryLocations.AddRange(
                new InventoryLocation { Id = Guid.NewGuid(), Code = InventoryLocationCode.Main.ToCode(), Name = "Main Store", SortOrder = 10, IsActive = true },
                new InventoryLocation { Id = Guid.NewGuid(), Code = InventoryLocationCode.Kitchen.ToCode(), Name = "Kitchen", SortOrder = 20, IsActive = true });
        }

        if (!await db.InventoryCategories.AnyAsync(ct))
        {
            db.InventoryCategories.AddRange(
                new InventoryCategory { Id = Guid.NewGuid(), Name = "Dry Goods", NameAm = "ደረቅ ምግቦች", SortOrder = 10, IsActive = true, CreatedAt = DateTime.UtcNow },
                new InventoryCategory { Id = Guid.NewGuid(), Name = "Fresh Produce", NameAm = "አትክልትና ፍራፍሬ", SortOrder = 20, IsActive = true, CreatedAt = DateTime.UtcNow },
                new InventoryCategory { Id = Guid.NewGuid(), Name = "Meat & Poultry", NameAm = "ስጋና ዶሮ", SortOrder = 30, IsActive = true, CreatedAt = DateTime.UtcNow },
                new InventoryCategory { Id = Guid.NewGuid(), Name = "Beverages", NameAm = "መጠጦች", SortOrder = 40, IsActive = true, CreatedAt = DateTime.UtcNow },
                new InventoryCategory { Id = Guid.NewGuid(), Name = "Cleaning & Supplies", NameAm = "የጽዳት ቁሳቁሶች", SortOrder = 50, IsActive = true, CreatedAt = DateTime.UtcNow });
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task EnsurePaymentProvidersAsync(RestaurantDbContext db, CancellationToken ct)
    {
        var providers = new[]
        {
            new PaymentProviderSetting
            {
                Code = WireFormat.BankTelebirr,
                Name = "Telebirr",
                Kind = PaymentProviderKind.Wallet,
                ProbeUrl = "https://transactioninfo.ethiotelecom.et/receipt/{reference}",
                SortOrder = 10
            },
            new PaymentProviderSetting
            {
                Code = WireFormat.BankCbe,
                Name = "Commercial Bank of Ethiopia",
                Kind = PaymentProviderKind.Bank,
                ProbeUrl = "https://mbreciept.cbe.com.et/{reference}",
                SortOrder = 20
            },
            new PaymentProviderSetting
            {
                Code = WireFormat.BankArifPay,
                Name = "Arif Pay",
                Kind = PaymentProviderKind.Gateway,
                ProbeUrl = "https://arifpay.net/",
                SortOrder = 30
            }
        };

        var existing = await db.PaymentProviderSettings.ToDictionaryAsync(p => p.Code, ct);

        foreach (var provider in providers)
        {
            if (existing.ContainsKey(provider.Code))
                continue;

            provider.Id = Guid.NewGuid();
            provider.IsAvailable = true;
            provider.UpdatedAt = DateTime.UtcNow;
            db.PaymentProviderSettings.Add(provider);
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task<Shift> EnsureShiftAsync(
        RestaurantDbContext db,
        string name,
        int startMinutes,
        int endMinutes,
        CancellationToken ct)
    {
        var shift = await db.Shifts.FirstOrDefaultAsync(s => s.Name == name, ct);
        if (shift is not null)
            return shift;

        shift = new Shift
        {
            Id = Guid.NewGuid(),
            Name = name,
            StartMinutes = startMinutes,
            EndMinutes = endMinutes,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Shifts.Add(shift);
        await db.SaveChangesAsync(ct);
        return shift;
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

        // Restaurants' own copies of the role must lose these grants too.
        var customStale = (await db.RestaurantRolePermissions
                .IgnoreQueryFilters()
                .Where(p => p.RestaurantRole.RoleId == role.Id)
                .ToListAsync(ct))
            .Where(p => ids.Contains(p.PermissionId))
            .ToList();

        if (customStale.Count > 0)
            db.RestaurantRolePermissions.RemoveRange(customStale);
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

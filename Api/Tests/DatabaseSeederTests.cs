using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RestaurantManagement.Api.Extensions;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Identity;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class DatabaseSeederTests
{
    [Fact]
    public async Task FreshDatabaseSeedsSuperAdminWithoutBusinessDefaults()
    {
        var databaseName = "CodexBootstrapSeeder_" + Guid.NewGuid().ToString("N");
        var connectionString =
            $"Server=(localdb)\\MSSQLLocalDB;Database={databaseName};Integrated Security=true;TrustServerCertificate=true;Connect Timeout=15";
        using var host = new HostBuilder()
            .ConfigureServices((_, services) =>
            {
                services.AddLogging();
                services.AddSingleton<TenantContext>();
                services.AddSingleton<ITenantContext>(provider => provider.GetRequiredService<TenantContext>());
                services.AddDbContext<RestaurantDbContext>(options => options.UseSqlServer(connectionString));
            })
            .Build();

        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        try
        {
            await DatabaseSeeder.SeedAsync(host.Services, "seed_test_admin", "isolated-test-password");

            var tenant = new TenantContext { BypassFilters = true };
            await using var db = new RestaurantDbContext(options, tenant);

            Assert.Empty(await db.Restaurants.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.Branches.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.Shifts.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.UserShifts.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.RestaurantSettings.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.MenuCategories.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.MenuItems.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.RestaurantTables.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.DiningSessions.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.Orders.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.Bills.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.Payments.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.UnitsOfMeasure.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.InventoryLocations.IgnoreQueryFilters().ToListAsync());
            Assert.Empty(await db.InventoryCategories.IgnoreQueryFilters().ToListAsync());
            var providers = await db.PaymentProviderSettings.IgnoreQueryFilters().ToListAsync();
            Assert.Equal(18, providers.Count);
            Assert.All(providers.Where(provider => !provider.IsIntegrated), provider => Assert.False(provider.IsAvailable));
            Assert.All(providers.Where(provider => provider.Code is not "ARIFPAY" and not "SKYPAY"),
                provider => Assert.True(provider.IsIntegrated && provider.IsAvailable));
            Assert.False(providers.Single(provider => provider.Code == "SKYPAY").IsIntegrated);
            Assert.True(providers.Single(provider => provider.Code == "ARIFPAY").IsAvailable);
            Assert.True(providers.Single(provider => provider.Code == "ARIFPAY").IsIntegrated);
            Assert.Equal("https://checkout.arifpay.net/", providers.Single(provider => provider.Code == "ARIFPAY").ProbeUrl);

            var cbe = providers.Single(provider => provider.Code == "CBE");
            cbe.IsAvailable = false;
            // Rows from before IsIntegrated existed: a hidden CBE stays hidden, a newly supported bank turns on.
            cbe.IsIntegrated = false;
            var boa = providers.Single(provider => provider.Code == "BOA");
            boa.IsIntegrated = false;
            boa.IsAvailable = false;

            // An owner let their storekeeper correct stock; a restart must not take that back.
            var restaurant = new Restaurant { Id = Guid.NewGuid(), Name = "Test", Slug = "test" };
            db.Restaurants.Add(restaurant);
            db.RestaurantRoles.Add(new RestaurantRole
            {
                Id = Guid.NewGuid(),
                RestaurantId = restaurant.Id,
                RoleId = (await db.Roles.SingleAsync(role => role.Name == Roles.Storekeeper)).Id,
                Permissions = [new() { PermissionId = (await db.Permissions.SingleAsync(p => p.Name == Permissions.InventoryAdjust)).Id }]
            });
            await db.SaveChangesAsync();

            await DatabaseSeeder.SeedAsync(host.Services, "seed_test_admin", "isolated-test-password");

            var reseeded = await db.PaymentProviderSettings.IgnoreQueryFilters().AsNoTracking().ToListAsync();
            Assert.Equal(18, reseeded.Count);
            Assert.False(reseeded.Single(provider => provider.Code == "CBE").IsAvailable);
            Assert.True(reseeded.Single(provider => provider.Code == "CBE").IsIntegrated);
            Assert.True(reseeded.Single(provider => provider.Code == "BOA").IsAvailable);
            Assert.Single(await db.RestaurantRolePermissions.IgnoreQueryFilters().AsNoTracking().ToListAsync());
            Assert.Empty(await db.FinanceCategories.IgnoreQueryFilters().ToListAsync());

            var admin = await db.Users.IgnoreQueryFilters().SingleAsync();
            Assert.Equal("seed_test_admin", admin.Username);
            Assert.Equal(UserRole.SuperAdmin, admin.Role);
            Assert.Null(admin.RestaurantId);
            Assert.Null(admin.BranchId);
            Assert.True(await db.Roles.AnyAsync(role => role.Name == "SuperAdmin"));
            Assert.NotEmpty(await db.Permissions.ToListAsync());
        }
        finally
        {
            await using var db = new RestaurantDbContext(options, new TenantContext());
            await db.Database.EnsureDeletedAsync();
        }
    }
}

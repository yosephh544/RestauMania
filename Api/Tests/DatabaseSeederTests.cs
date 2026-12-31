using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RestaurantManagement.Api.Extensions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Identity;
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
            Assert.Empty(await db.PaymentProviderSettings.IgnoreQueryFilters().ToListAsync());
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

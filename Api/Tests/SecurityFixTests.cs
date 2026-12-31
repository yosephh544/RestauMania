using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RestaurantManagement.Implementation.Dtos.Authorization;
using RestaurantManagement.Implementation.Dtos.Menu;
using RestaurantManagement.Implementation.Dtos.Payment;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Payment;
using RestaurantManagement.Implementation.Services.Authentication;
using RestaurantManagement.Implementation.Services.Authorization;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Implementation.Services.Menu;
using RestaurantManagement.Implementation.Services.Payment;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Menu;
using Xunit;

namespace RestaurantManagement.Tests;

/// <summary>Regression tests for the security audit fixes (C2, H1, M2, M4).</summary>
public sealed class SecurityFixTests
{
    private sealed record Actor(Guid? UserId, string? Role) : ICurrentUserService
    {
        public string? Phone => null;
        public bool IsAuthenticated => true;
        public bool HasPermission(string permission) => true;
    }

    private sealed class NoBank : IBankReceiptVerifier
    {
        public Task<BankReceipt> VerifyAsync(RecordDigitalPaymentRequest request, string? cbeAccount, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private static RestaurantDbContext Database(string name, ITenantContext? tenant = null) =>
        new(new DbContextOptionsBuilder<RestaurantDbContext>().UseInMemoryDatabase(name).Options, tenant);

    // ---- M2: PIN sign-in for every restaurant role ----

    [Theory]
    [InlineData(Roles.SuperAdmin, false)]
    [InlineData(Roles.Owner, true)]
    [InlineData(Roles.Manager, true)]
    [InlineData(Roles.Waiter, true)]
    [InlineData(Roles.Cashier, true)]
    [InlineData(Roles.Kitchen, true)]
    public void Every_restaurant_role_may_use_a_pin(string role, bool allowed) =>
        Assert.Equal(allowed, Roles.CanUsePin(role));

    // ---- C2: role edits stay inside one restaurant ----

    private sealed class RoleWorld
    {
        public string Name { get; } = "Roles_" + Guid.NewGuid().ToString("N");
        public Guid RestaurantA { get; } = Guid.NewGuid();
        public Guid RestaurantB { get; } = Guid.NewGuid();
        public Guid OwnerRole { get; } = Guid.NewGuid();
        public Guid ManagerRole { get; } = Guid.NewGuid();
        public Guid WaiterRole { get; } = Guid.NewGuid();
        public Guid OwnerA { get; } = Guid.NewGuid();
        public Guid ManagerA { get; } = Guid.NewGuid();
        public Guid View { get; } = Guid.NewGuid();
        public Guid Create { get; } = Guid.NewGuid();
        public Guid Refund { get; } = Guid.NewGuid();

        public RoleWorld()
        {
            using var db = Database(Name);
            db.Permissions.AddRange(
                new Permission { Id = View, Name = "orders.view" },
                new Permission { Id = Create, Name = "orders.create" },
                new Permission { Id = Refund, Name = "payments.refund" });
            db.Roles.AddRange(
                new Role { Id = OwnerRole, Name = Roles.Owner },
                new Role { Id = ManagerRole, Name = Roles.Manager },
                new Role { Id = WaiterRole, Name = Roles.Waiter });
            db.RolePermissions.AddRange(
                new RolePermission { RoleId = OwnerRole, PermissionId = View },
                new RolePermission { RoleId = OwnerRole, PermissionId = Create },
                new RolePermission { RoleId = OwnerRole, PermissionId = Refund },
                new RolePermission { RoleId = ManagerRole, PermissionId = View },
                new RolePermission { RoleId = ManagerRole, PermissionId = Create },
                new RolePermission { RoleId = WaiterRole, PermissionId = View });
            db.Users.AddRange(
                new User { Id = OwnerA, FullName = "Owner A", Username = "owner_a", RoleId = OwnerRole, RestaurantId = RestaurantA, IsActive = true },
                new User { Id = ManagerA, FullName = "Manager A", Username = "manager_a", RoleId = ManagerRole, RestaurantId = RestaurantA, IsActive = true });
            db.SaveChanges();
        }

        public RoleService ServiceFor(RestaurantDbContext db, TenantContext tenant, Guid userId, string role) =>
            new(db, tenant, new Actor(userId, role));
    }

    [Fact]
    public async Task Owner_role_edit_changes_only_their_own_restaurant()
    {
        var world = new RoleWorld();
        var tenant = new TenantContext();
        tenant.Set(world.RestaurantA, Guid.NewGuid(), false);
        await using (var db = Database(world.Name, tenant))
        {
            await world.ServiceFor(db, tenant, world.OwnerA, Roles.Owner).UpdatePermissionsAsync(
                world.WaiterRole, new UpdateRolePermissionsRequest { Permissions = ["orders.view", "orders.create"] });
        }

        await using var check = Database(world.Name);
        var inA = await EffectivePermissions.ForRoleAsync(check, world.WaiterRole, world.RestaurantA);
        var inB = await EffectivePermissions.ForRoleAsync(check, world.WaiterRole, world.RestaurantB);
        Assert.Equal(new[] { "orders.create", "orders.view" }, inA.OrderBy(x => x));
        Assert.Equal(new[] { "orders.view" }, inB.OrderBy(x => x));
        Assert.Single(await check.RolePermissions.Where(rp => rp.RoleId == world.WaiterRole).ToListAsync());
    }

    [Fact]
    public async Task Manager_cannot_grant_a_permission_they_do_not_hold()
    {
        var world = new RoleWorld();
        var tenant = new TenantContext();
        tenant.Set(world.RestaurantA, Guid.NewGuid(), false);
        await using var db = Database(world.Name, tenant);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            world.ServiceFor(db, tenant, world.ManagerA, Roles.Manager).UpdatePermissionsAsync(
                world.WaiterRole, new UpdateRolePermissionsRequest { Permissions = ["orders.view", "payments.refund"] }));
    }

    [Fact]
    public async Task Manager_cannot_edit_their_own_role()
    {
        var world = new RoleWorld();
        var tenant = new TenantContext();
        tenant.Set(world.RestaurantA, Guid.NewGuid(), false);
        await using var db = Database(world.Name, tenant);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            world.ServiceFor(db, tenant, world.ManagerA, Roles.Manager).UpdatePermissionsAsync(
                world.ManagerRole, new UpdateRolePermissionsRequest { Permissions = ["orders.view"] }));
    }

    [Fact]
    public async Task Owner_without_a_restaurant_cannot_change_the_platform_defaults()
    {
        var world = new RoleWorld();
        var tenant = new TenantContext();
        await using var db = Database(world.Name, tenant);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            world.ServiceFor(db, tenant, world.OwnerA, Roles.Owner).UpdatePermissionsAsync(
                world.WaiterRole, new UpdateRolePermissionsRequest { Permissions = ["orders.view"] }));
    }

    // ---- H1: payment webhook ----

    private static PaymentService Payments(RestaurantDbContext db, string? secret) =>
        new(db, new Actor(null, null), new NoBank(),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Arifpay:WebhookSecret"] = secret
            }).Build(),
            NullLogger<PaymentService>.Instance);

    private static string Sign(string secret, string raw)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }

    [Fact]
    public async Task Webhook_is_refused_when_no_secret_is_configured()
    {
        await using var db = Database("Webhook_" + Guid.NewGuid().ToString("N"));
        await Assert.ThrowsAsync<ServiceUnavailableException>(() =>
            Payments(db, "").HandleArifpayWebhookAsync(new ArifpayWebhookPayload
            {
                SessionId = "s1", Status = "PAID", Amount = 100m
            }));
    }

    [Fact]
    public async Task Webhook_with_a_bad_signature_is_refused()
    {
        await using var db = Database("Webhook_" + Guid.NewGuid().ToString("N"));
        const string raw = """{"sessionId":"s1","status":"PAID","amount":100}""";
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            Payments(db, "secret").HandleArifpayWebhookAsync(new ArifpayWebhookPayload
            {
                RawPayload = raw, Signature = Sign("other", raw)
            }));
    }

    [Fact]
    public async Task Webhook_ignores_unsigned_envelope_fields()
    {
        await using var db = Database("Webhook_" + Guid.NewGuid().ToString("N"));
        // The signed body carries no status; a forged envelope "PAID" must not fill it in.
        const string raw = """{"sessionId":"s1","amount":100}""";
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Payments(db, "secret").HandleArifpayWebhookAsync(new ArifpayWebhookPayload
            {
                RawPayload = raw, Signature = Sign("secret", raw),
                SessionId = "s1", Status = "PAID", Amount = 100m
            }));
    }

    // ---- M4: menu image URLs ----

    [Fact]
    public async Task Menu_item_image_must_be_the_items_own_upload()
    {
        await using var db = Database("Menu_" + Guid.NewGuid().ToString("N"));
        var category = new MenuCategory { Id = Guid.NewGuid(), Name = "Food", IsActive = true };
        var item = new MenuItem { Id = Guid.NewGuid(), CategoryId = category.Id, Category = category, Name = "Tibs", UnitPrice = 10m, IsAvailable = true,
            FastingType = RestaurantManagement.Infrustructure.Enums.Menu.MenuItemFastingType.NonFasting };
        var other = Guid.NewGuid();
        db.MenuCategories.Add(category);
        db.MenuItems.Add(item);
        await db.SaveChangesAsync();
        var service = new MenuService(db);

        var external = await Assert.ThrowsAsync<ValidationException>(() => service.UpdateMenuItemAsync(item.Id,
            new UpdateMenuItemRequest { ImageUrl = "https://evil.example/x.png" }));
        Assert.Contains("ImageUrl", external.Errors!.Keys);
        var foreign = await Assert.ThrowsAsync<ValidationException>(() => service.UpdateMenuItemAsync(item.Id,
            new UpdateMenuItemRequest { ImageUrl = $"/uploads/menu/{other:N}-{Guid.NewGuid():N}.png" }));
        Assert.Contains("ImageUrl", foreign.Errors!.Keys);

        var own = $"/uploads/menu/{item.Id:N}-{Guid.NewGuid():N}.png";
        var updated = await service.UpdateMenuItemAsync(item.Id, new UpdateMenuItemRequest { ImageUrl = own });
        Assert.Equal(own, updated.ImageUrl);
    }

    [Fact]
    public async Task New_menu_item_cannot_carry_an_image_link()
    {
        await using var db = Database("Menu_" + Guid.NewGuid().ToString("N"));
        var category = new MenuCategory { Id = Guid.NewGuid(), Name = "Food", IsActive = true };
        db.MenuCategories.Add(category);
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<ValidationException>(() => new MenuService(db).CreateMenuItemAsync(new CreateMenuItemRequest
        {
            CategoryId = category.Id, Name = "Tibs", UnitPrice = 10m, ImageUrl = "https://evil.example/x.png",
            FastingType = RestaurantManagement.Infrustructure.Enums.Menu.MenuItemFastingType.NonFasting
        }));
        Assert.Contains("ImageUrl", error.Errors!.Keys);
    }

    // ---- L3: password reset requests ----

    [Fact]
    public async Task Reset_requests_are_limited_to_the_callers_restaurant_and_rank()
    {
        var world = new RoleWorld();
        var ownerResetA = Guid.NewGuid();
        var waiterResetB = Guid.NewGuid();
        await using (var seed = Database(world.Name))
        {
            var waiterB = new User { Id = Guid.NewGuid(), FullName = "Waiter B", Username = "waiter_b", RoleId = world.WaiterRole, RestaurantId = world.RestaurantB, IsActive = true };
            seed.Users.Add(waiterB);
            seed.PasswordResetRequests.AddRange(
                new PasswordResetRequest { Id = ownerResetA, UserId = world.OwnerA },
                new PasswordResetRequest { Id = waiterResetB, UserId = waiterB.Id });
            await seed.SaveChangesAsync();
        }

        var tenant = new TenantContext();
        tenant.Set(world.RestaurantA, Guid.NewGuid(), false);
        await using var db = Database(world.Name, tenant);
        var service = new PasswordResetService(db, new Actor(world.ManagerA, Roles.Manager), tenant);

        await Assert.ThrowsAsync<ForbiddenException>(() => service.DismissAsync(ownerResetA));
        await Assert.ThrowsAsync<NotFoundException>(() => service.DismissAsync(waiterResetB));
        Assert.Empty(await service.ListAsync("ALL"));
    }
}

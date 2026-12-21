using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.QrMenu;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Orders;
using RestaurantManagement.Implementation.Services.QrMenu;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Billing;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Menu;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class QrMenuServiceTests
{
    private sealed class Actor : ICurrentUserService
    {
        public Guid? UserId { get; init; }
        public string? Role => "Waiter";
        public string? Phone => null;
        public bool IsAuthenticated => true;
        public bool HasPermission(string permission) => true;
    }

    private sealed class Numbers : IDailyNumberService
    {
        public Task<string> NextOrderNumberAsync(CancellationToken ct = default) => Task.FromResult("O-QR");
        public Task<string> NextBillNumberAsync(CancellationToken ct = default) => Task.FromResult("B-QR");
        public Task<string> NextPurchaseNumberAsync(CancellationToken ct = default) => Task.FromResult("P-QR");
        public Task<string> NextTransferNumberAsync(CancellationToken ct = default) => Task.FromResult("T-QR");
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public RestaurantDbContext Db { get; } = new(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase("QrMenu_" + Guid.NewGuid().ToString("N")).Options);

        public Guid RestaurantId { get; } = Guid.NewGuid();
        public Guid BranchId { get; } = Guid.NewGuid();
        public Guid DishId { get; } = Guid.NewGuid();
        public Guid SoldOutId { get; } = Guid.NewGuid();
        public Guid WaiterId { get; } = Guid.NewGuid();
        public QrMenuService Service { get; }

        public Fixture(bool onlineServicesAllowed = true, bool restaurantActive = true)
        {
            Db.Restaurants.Add(new Restaurant
            {
                Id = RestaurantId, Name = "Majete Corner", Slug = "majete",
                IsActive = restaurantActive, OnlineServicesAllowed = onlineServicesAllowed
            });
            Db.Branches.Add(new Branch
            {
                Id = BranchId, RestaurantId = RestaurantId, Name = "Main", Code = "MAIN", IsActive = true
            });
            Db.RestaurantSettings.Add(new RestaurantSettings
            {
                Id = Guid.NewGuid(), BranchId = BranchId, RestaurantName = "Majete Corner", BranchName = "Main"
            });
            var category = new MenuCategory
            {
                Id = Guid.NewGuid(), RestaurantId = RestaurantId, Name = "Food", DisplayOrder = 1, IsActive = true
            };
            Db.MenuCategories.Add(category);
            Db.MenuItems.AddRange(
                new MenuItem
                {
                    Id = DishId, RestaurantId = RestaurantId, CategoryId = category.Id, Name = "Tibs",
                    UnitPrice = 250m, TaxRate = 15m, IsAvailable = true
                },
                new MenuItem
                {
                    Id = SoldOutId, RestaurantId = RestaurantId, CategoryId = category.Id, Name = "Kitfo",
                    UnitPrice = 300m, TaxRate = 15m, IsAvailable = false
                });
            Db.Users.Add(new User { Id = WaiterId, FullName = "Waiter", Username = "qr_waiter", IsActive = true });
            Db.SaveChanges();
            Db.ChangeTracker.Clear();

            var actor = new Actor { UserId = WaiterId };
            Service = new QrMenuService(Db, new OrderService(Db, actor, new Numbers()), actor);
        }

        public PlaceCustomerOrderRequest DineIn(int quantity = 2) => new()
        {
            TableNumber = "T5",
            CustomerName = "Abebe",
            Items = new() { new PlaceCustomerOrderItem { MenuItemId = DishId, Quantity = quantity } }
        };

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task PublicMenu_IsServed_WithOrderingFlag_WhenOrderingEnabled()
    {
        await using var fx = new Fixture();

        var menu = await fx.Service.GetMenuAsync("majete");

        Assert.Equal("Majete Corner", menu.RestaurantName);
        Assert.True(menu.OnlineServicesEnabled);
        Assert.Single(menu.Branches);
        Assert.Equal(2, Assert.Single(menu.Categories).Items.Count);
    }

    [Fact]
    public async Task PublicMenu_IsAlwaysServed_ButOrderingIsRefused_WhenOrderingDisabled()
    {
        await using var fx = new Fixture(onlineServicesAllowed: false);

        var menu = await fx.Service.GetMenuAsync("majete");

        Assert.False(menu.OnlineServicesEnabled);
        Assert.Equal(2, Assert.Single(menu.Categories).Items.Count);
        await Assert.ThrowsAsync<ConflictException>(() => fx.Service.PlaceOrderAsync("majete", fx.DineIn()));
        Assert.Empty(await fx.Db.CustomerOrders.ToListAsync());
    }

    [Fact]
    public async Task PublicMenu_IsNotFound_WhenRestaurantSuspended()
    {
        await using var fx = new Fixture(restaurantActive: false);

        await Assert.ThrowsAsync<NotFoundException>(() => fx.Service.GetMenuAsync("majete"));
        await Assert.ThrowsAsync<NotFoundException>(() => fx.Service.PlaceOrderAsync("majete", fx.DineIn()));
    }

    [Fact]
    public async Task PlaceOrder_QueuesPendingCustomerOrder()
    {
        await using var fx = new Fixture();

        var placed = await fx.Service.PlaceOrderAsync("majete", fx.DineIn(quantity: 2));

        Assert.Equal("PENDING", placed.Status);
        Assert.Equal(500m, placed.EstimatedTotal);
        Assert.StartsWith("QR-", placed.Code);
        var stored = await fx.Db.CustomerOrders.Include(o => o.Items).SingleAsync();
        Assert.Equal(fx.BranchId, stored.BranchId);
        Assert.Equal(fx.BranchId, Assert.Single(stored.Items).BranchId);
        Assert.Empty(await fx.Db.Orders.ToListAsync());
    }

    [Fact]
    public async Task PlaceOrder_RejectsUnavailableItemsAndMissingTable()
    {
        await using var fx = new Fixture();

        var soldOut = fx.DineIn();
        soldOut.Items[0].MenuItemId = fx.SoldOutId;
        await Assert.ThrowsAsync<ConflictException>(() => fx.Service.PlaceOrderAsync("majete", soldOut));

        var noTable = fx.DineIn();
        noTable.TableNumber = null;
        await Assert.ThrowsAsync<ValidationException>(() => fx.Service.PlaceOrderAsync("majete", noTable));
    }

    [Fact]
    public async Task Accept_CreatesRegularOrderOwnedByStaff_AndCannotRunTwice()
    {
        await using var fx = new Fixture();
        var placed = await fx.Service.PlaceOrderAsync("majete", fx.DineIn(quantity: 3));
        fx.Db.ChangeTracker.Clear();

        var order = await fx.Service.AcceptAsync(placed.Id);

        var stored = await fx.Db.Orders.Include(o => o.OrderItems).SingleAsync();
        Assert.Equal(order.Id, stored.Id);
        Assert.Equal(fx.WaiterId, stored.WaiterId);
        Assert.Equal("T5", stored.TableNumber);
        Assert.Equal(3, Assert.Single(stored.OrderItems).Quantity);
        Assert.Contains(placed.Code, stored.CustomerNotes);

        var customerOrder = await fx.Db.CustomerOrders.AsNoTracking().SingleAsync();
        Assert.Equal(CustomerOrderStatus.Accepted, customerOrder.Status);
        Assert.Equal(order.Id, customerOrder.OrderId);

        await Assert.ThrowsAsync<ConflictException>(() => fx.Service.AcceptAsync(placed.Id));
        Assert.Single(await fx.Db.Orders.ToListAsync());
    }

    [Fact]
    public async Task Reject_IsVisibleToCustomer()
    {
        await using var fx = new Fixture();
        var placed = await fx.Service.PlaceOrderAsync("majete", fx.DineIn());
        fx.Db.ChangeTracker.Clear();

        await fx.Service.RejectAsync(placed.Id, new RejectCustomerOrderRequest { Reason = "Kitchen closed" });
        var seen = await fx.Service.GetCustomerOrderAsync("majete", placed.Id);

        Assert.Equal("REJECTED", seen.Status);
        Assert.Equal("Kitchen closed", seen.RejectionReason);
        Assert.Empty(await fx.Db.Orders.ToListAsync());
    }

    [Fact]
    public async Task PlaceOrder_RejectsTableThatIsNotOneOfTheBranchTables()
    {
        await using var fx = new Fixture();
        fx.Db.RestaurantTables.Add(new RestaurantTable { Id = Guid.NewGuid(), BranchId = fx.BranchId, Number = "T1", IsActive = true });
        await fx.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<ValidationException>(() => fx.Service.PlaceOrderAsync("majete", fx.DineIn()));
        Assert.Empty(await fx.Db.CustomerOrders.ToListAsync());
    }

    [Fact]
    public async Task PlaceOrder_AcceptsARealTable_UsingItsStoredNumber()
    {
        await using var fx = new Fixture();
        fx.Db.RestaurantTables.Add(new RestaurantTable { Id = Guid.NewGuid(), BranchId = fx.BranchId, Number = "T5", IsActive = true });
        await fx.Db.SaveChangesAsync();

        var request = fx.DineIn();
        request.TableNumber = "t5";
        await fx.Service.PlaceOrderAsync("majete", request);

        Assert.Equal("T5", Assert.Single(await fx.Db.CustomerOrders.IgnoreQueryFilters().ToListAsync()).TableNumber);
    }
}

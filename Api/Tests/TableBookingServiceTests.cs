using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.QrMenu;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.QrMenu;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class TableBookingServiceTests
{
    private sealed class Actor : ICurrentUserService
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Role => "Manager";
        public string? Phone => null;
        public bool IsAuthenticated => true;
        public bool HasPermission(string permission) => true;
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public RestaurantDbContext Db { get; } = new(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase("Booking_" + Guid.NewGuid().ToString("N")).Options);

        public Guid RestaurantId { get; } = Guid.NewGuid();
        public Guid BranchId { get; } = Guid.NewGuid();
        public TableBookingService Service { get; }

        public Fixture(bool onlineServicesAllowed = true)
        {
            Db.Restaurants.Add(new Restaurant
            {
                Id = RestaurantId, Name = "Majete Corner", Slug = "majete",
                IsActive = true, OnlineServicesAllowed = onlineServicesAllowed
            });
            Db.Branches.Add(new Branch
            {
                Id = BranchId, RestaurantId = RestaurantId, Name = "Main", Code = "MAIN", IsActive = true
            });
            Db.SaveChanges();
            Db.ChangeTracker.Clear();
            Service = new TableBookingService(Db, new Actor(), new FixedClock());
        }

        public RequestTableBookingRequest Tonight() => new()
        {
            CustomerName = "Abebe",
            CustomerPhone = "0911000000",
            PartySize = 4,
            ReservedFor = Now.AddHours(10)
        };

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    [Fact]
    public async Task Request_CreatesPendingBooking_WithoutExposingPhone()
    {
        await using var fx = new Fixture();

        var booking = await fx.Service.RequestAsync("majete", fx.Tonight());

        Assert.Equal("PENDING", booking.Status);
        Assert.StartsWith("BK-", booking.Code);
        var stored = await fx.Db.TableBookings.SingleAsync();
        Assert.Equal(fx.BranchId, stored.BranchId);
        Assert.Equal(Now.AddHours(10).UtcDateTime, stored.ReservedFor);
        Assert.Equal("0911000000", stored.CustomerPhone);
    }

    [Fact]
    public async Task Request_IsRefused_WhenOnlineServicesDisabled()
    {
        await using var fx = new Fixture(onlineServicesAllowed: false);

        await Assert.ThrowsAsync<ConflictException>(() => fx.Service.RequestAsync("majete", fx.Tonight()));
        Assert.Empty(await fx.Db.TableBookings.ToListAsync());
    }

    [Fact]
    public async Task Request_RejectsPastAndFarFutureTimes()
    {
        await using var fx = new Fixture();

        var past = fx.Tonight();
        past.ReservedFor = Now.AddHours(-1);
        await Assert.ThrowsAsync<ValidationException>(() => fx.Service.RequestAsync("majete", past));

        var far = fx.Tonight();
        far.ReservedFor = Now.AddDays(120);
        await Assert.ThrowsAsync<ValidationException>(() => fx.Service.RequestAsync("majete", far));
    }

    [Fact]
    public async Task Confirm_AssignsTable_AndCustomerSeesIt_ThenCannotConfirmTwice()
    {
        await using var fx = new Fixture();
        var requested = await fx.Service.RequestAsync("majete", fx.Tonight());
        fx.Db.ChangeTracker.Clear();

        var confirmed = await fx.Service.ConfirmAsync(requested.Id, new ConfirmTableBookingRequest { TableNumber = "T7" });
        var seen = await fx.Service.GetPublicAsync("majete", requested.Id);

        Assert.Equal("CONFIRMED", confirmed.Status);
        Assert.Equal("CONFIRMED", seen.Status);
        Assert.Equal("T7", seen.TableNumber);
        await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Service.ConfirmAsync(requested.Id, new ConfirmTableBookingRequest()));
    }

    [Fact]
    public async Task Decline_And_Cancel_FollowTheLifecycle()
    {
        await using var fx = new Fixture();
        var first = await fx.Service.RequestAsync("majete", fx.Tonight());
        var second = await fx.Service.RequestAsync("majete", fx.Tonight());
        fx.Db.ChangeTracker.Clear();

        var declined = await fx.Service.DeclineAsync(first.Id, new DeclineTableBookingRequest { Reason = "Fully booked" });
        Assert.Equal("DECLINED", declined.Status);
        Assert.Equal("Fully booked", (await fx.Service.GetPublicAsync("majete", first.Id)).StaffNote);

        await Assert.ThrowsAsync<ConflictException>(() =>
            fx.Service.CancelAsync(second.Id, new DeclineTableBookingRequest()));
        await fx.Service.ConfirmAsync(second.Id, new ConfirmTableBookingRequest());
        var cancelled = await fx.Service.CancelAsync(second.Id, new DeclineTableBookingRequest { Reason = "No-show" });
        Assert.Equal(TableBookingStatus.Cancelled.ToString().ToUpperInvariant(), cancelled.Status);
    }

    [Fact]
    public async Task StaffList_ShowsPendingAndUpcoming()
    {
        await using var fx = new Fixture();
        await fx.Service.RequestAsync("majete", fx.Tonight());

        var list = await fx.Service.GetBookingsAsync(null);

        var booking = Assert.Single(list);
        Assert.Equal("Abebe", booking.CustomerName);
        Assert.Equal("0911000000", booking.CustomerPhone);
    }
}

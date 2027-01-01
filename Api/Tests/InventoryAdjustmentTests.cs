using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Inventory;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

/// <summary>Waste, counts and corrections, and which of them wait for approval.</summary>
public sealed class InventoryAdjustmentTests
{
    private sealed class Actor : ICurrentUserService
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Role => Roles.Storekeeper;
        public string? Phone => null;
        public bool IsAuthenticated => true;
        public bool CanApprove { get; set; }
        public bool HasPermission(string permission) => permission != Permissions.InventoryApprove || CanApprove;
    }

    private sealed class Fixture : IDisposable
    {
        private readonly DbContextOptions<RestaurantDbContext> _options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase("Adjust_" + Guid.NewGuid().ToString("N")).Options;

        public Guid Store { get; } = Guid.NewGuid();
        public Guid Rice { get; } = Guid.NewGuid();
        public Guid Salt { get; } = Guid.NewGuid();
        public Guid Kg { get; } = Guid.NewGuid();
        public Guid Bag { get; } = Guid.NewGuid();
        public Actor Actor { get; } = new();
        public TenantContext Tenant { get; } = new();
        public RestaurantDbContext Db { get; }
        public InventoryAdjustmentService Service { get; }

        /// <summary>10 KG of rice at 20 ETB, and salt that has never been stocked.</summary>
        public Fixture(decimal threshold, decimal riceCost = 20m)
        {
            var restaurant = Guid.NewGuid();
            var branch = Guid.NewGuid();
            var category = Guid.NewGuid();
            Tenant.Set(restaurant, branch, isSuperAdmin: false);
            Db = new RestaurantDbContext(_options, Tenant);
            Service = new InventoryAdjustmentService(Db, Actor);

            Db.Restaurants.Add(new Restaurant { Id = restaurant, Name = "Test", Slug = "test", InventoryAllowed = true });
            Db.Branches.Add(new Branch { Id = branch, RestaurantId = restaurant, Name = "Main", Code = "MAIN" });
            Db.RestaurantSettings.Add(new RestaurantSettings
            {
                Id = Guid.NewGuid(), BranchId = branch, InventoryAdjustmentApprovalThreshold = threshold
            });
            Db.UnitsOfMeasure.AddRange(
                new UnitOfMeasure { Id = Kg, Code = "KG", Name = "Kilogram", Kind = UnitKind.Weight, IsActive = true },
                new UnitOfMeasure { Id = Bag, Code = "BAG", Name = "Bag", Kind = UnitKind.Weight, IsActive = true });
            Db.InventoryCategories.Add(new InventoryCategory { Id = category, Name = "Dry", IsActive = true });
            Db.InventoryItems.AddRange(Item(Rice, "Rice", category), Item(Salt, "Salt", category));
            Db.InventoryLocations.Add(new InventoryLocation { Id = Store, Name = "Store", AllBranches = true, IsActive = true });
            Db.InventoryBalances.Add(new InventoryBalance
            {
                Id = Guid.NewGuid(), ItemId = Rice, LocationId = Store, Quantity = 10m, AverageCost = riceCost
            });
            Db.SaveChanges();
            Db.ChangeTracker.Clear();
        }

        private InventoryItem Item(Guid id, string name, Guid category) => new()
        {
            Id = id, Name = name, CategoryId = category, BaseUnitId = Kg, IsActive = true,
            Units =
            [
                new() { Id = Guid.NewGuid(), UnitId = Kg, FactorToBase = 1m, IsDefaultPurchase = true },
                new() { Id = Guid.NewGuid(), UnitId = Bag, FactorToBase = 50m }
            ]
        };

        public RestaurantDbContext Another() => new(_options, Tenant);

        public async Task<decimal> OnHandAsync(Guid item)
            => (await Db.InventoryBalances.AsNoTracking().FirstOrDefaultAsync(b => b.ItemId == item))?.Quantity ?? 0m;

        public Task<List<StockTransaction>> MovementsAsync() => Db.StockTransactions.AsNoTracking().ToListAsync();

        public Task<StockAdjustmentDto> CountAsync(decimal counted)
            => Service.RecordCountCorrectionAsync(new() { LocationId = Store, ItemId = Rice, UnitId = Kg, CountedQuantity = counted });

        public Task<StockAdjustmentDto> CorrectAsync(decimal change, string? note = "Found behind the shelf", Guid? unit = null)
            => Service.RecordCorrectionAsync(new()
            {
                LocationId = Store, ItemId = Rice, UnitId = unit ?? Kg, QuantityChange = change, Note = note
            });

        public void Dispose() => Db.Dispose();
    }

    [Theory]
    [InlineData(40, 2, "POSTED")]  // 2 KG x 20 = 40, exactly at the threshold
    [InlineData(40, 3, "PENDING")] // 60
    [InlineData(0, 1, "PENDING")]  // zero: all waste waits
    public async Task Waste_FollowsTheThresholdToo(int threshold, int wasted, string status)
    {
        using var f = new Fixture(threshold);

        var waste = await f.Service.RecordWasteAsync(new() { LocationId = f.Store, ItemId = f.Rice, UnitId = f.Kg, Quantity = wasted });

        Assert.Equal(status, waste.Status);
        if (status == "PENDING")
        {
            Assert.Equal(10m, await f.OnHandAsync(f.Rice));
            Assert.Empty(await f.MovementsAsync());
            f.Actor.CanApprove = true;
            await f.Service.ApproveAsync(waste.Id);
        }

        Assert.Equal(10m - wasted, await f.OnHandAsync(f.Rice));
        Assert.Equal(StockTransactionType.Waste, Assert.Single(await f.MovementsAsync()).Type);
        await Assert.ThrowsAsync<ValidationException>(() => f.Service.RecordWasteAsync(
            new() { LocationId = f.Store, ItemId = f.Rice, UnitId = f.Kg, Quantity = 11m }));
    }

    [Theory]
    [InlineData(40, 8, "POSTED")]   // 2 KG x 20 = 40, exactly at the threshold
    [InlineData(40, 7, "PENDING")]  // 60
    [InlineData(40, 13, "PENDING")] // a surplus is checked too
    [InlineData(0, 9, "PENDING")]   // zero: every correction waits
    public async Task Threshold_DecidesWhetherACountWaits(int threshold, int counted, string status)
    {
        using var f = new Fixture(threshold);

        var count = await f.CountAsync(counted);

        Assert.Equal(status, count.Status);
        Assert.Equal(status == "POSTED" ? counted : 10m, await f.OnHandAsync(f.Rice));
        Assert.Equal(status == "POSTED" ? 1 : 0, (await f.MovementsAsync()).Count);
    }

    [Fact]
    public async Task Approver_PostsTheirOwnCountAtOnce()
    {
        using var f = new Fixture(threshold: 0m);
        f.Actor.CanApprove = true;

        Assert.Equal("POSTED", (await f.CountAsync(3m)).Status);
        Assert.Equal(3m, await f.OnHandAsync(f.Rice));
    }

    [Fact]
    public async Task CountingZero_EmptiesTheBalance()
    {
        using var f = new Fixture(threshold: 1000m);

        Assert.Equal(-10m, (await f.CountAsync(0m)).QuantityDelta);
        Assert.Equal(0m, await f.OnHandAsync(f.Rice));
    }

    [Fact]
    public async Task StockWithoutACost_WaitsEvenUnderTheThreshold()
    {
        using var f = new Fixture(threshold: 1000m, riceCost: 0m);

        Assert.Equal("PENDING", (await f.CountAsync(1m)).Status);
        Assert.Equal(10m, await f.OnHandAsync(f.Rice));
    }

    [Fact]
    public async Task Correction_AddsAndRemoves_AndNeedsAReason()
    {
        using var f = new Fixture(threshold: 5000m);

        await f.CorrectAsync(1m, unit: f.Bag);
        Assert.Equal(60m, await f.OnHandAsync(f.Rice));
        await f.CorrectAsync(-2m);
        Assert.Equal(58m, await f.OnHandAsync(f.Rice));
        Assert.All(await f.MovementsAsync(), m => Assert.Equal(StockTransactionType.Adjustment, m.Type));

        await Assert.ThrowsAsync<ValidationException>(() => f.CorrectAsync(1m, note: " "));
        await Assert.ThrowsAsync<ValidationException>(() => f.CorrectAsync(0m));
        await Assert.ThrowsAsync<ValidationException>(() => f.CorrectAsync(-59m));
        Assert.Equal(58m, await f.OnHandAsync(f.Rice));
    }

    [Fact]
    public async Task StockCount_JudgesEachItemOnItsOwn_AndSkipsMatches()
    {
        using var f = new Fixture(threshold: 100m);

        var result = await f.Service.RecordStockCountAsync(new()
        {
            LocationId = f.Store, Note = "Month end",
            Lines =
            [
                new() { ItemId = f.Rice, UnitId = f.Kg, CountedQuantity = 9m },
                new() { ItemId = f.Salt, UnitId = f.Kg, CountedQuantity = 2m }
            ]
        });

        Assert.Equal("POSTED", result.Single(r => r.ItemId == f.Rice).Status);
        Assert.Equal("PENDING", result.Single(r => r.ItemId == f.Salt).Status); // never bought, so no cost
        Assert.Equal(9m, await f.OnHandAsync(f.Rice));
        Assert.Equal(0m, await f.OnHandAsync(f.Salt));

        await Assert.ThrowsAsync<ValidationException>(() => f.Service.RecordStockCountAsync(new()
        {
            LocationId = f.Store, Lines = [new() { ItemId = f.Rice, UnitId = f.Kg, CountedQuantity = 9m }]
        }));
    }

    [Fact]
    public async Task Approve_MovesStock_RejectLeavesIt_AndNeitherHappensTwice()
    {
        using var f = new Fixture(threshold: 0m);
        var approved = await f.CorrectAsync(-3m);
        var rejected = await f.CorrectAsync(-2m);
        f.Actor.CanApprove = true;

        await f.Service.ApproveAsync(approved.Id);
        await f.Service.RejectAsync(rejected.Id);

        Assert.Equal(7m, await f.OnHandAsync(f.Rice));
        Assert.Equal(StockTransactionType.Adjustment, Assert.Single(await f.MovementsAsync()).Type);
        await Assert.ThrowsAsync<ConflictException>(() => f.Service.ApproveAsync(approved.Id));
        await Assert.ThrowsAsync<ConflictException>(() => f.Service.ApproveAsync(rejected.Id));
        Assert.Equal(7m, await f.OnHandAsync(f.Rice));
    }

    [Fact]
    public async Task TwoManagersApprovingTogether_MoveStockOnce()
    {
        using var f = new Fixture(threshold: 0m);
        var pending = await f.CorrectAsync(-3m);
        f.Actor.CanApprove = true;
        f.Db.ChangeTracker.Clear();

        // The first manager has the request open while the second one decides it.
        _ = await f.Db.StockAdjustments.Include(a => a.Item).SingleAsync(a => a.Id == pending.Id);
        using (var other = f.Another())
            await new InventoryAdjustmentService(other, f.Actor).ApproveAsync(pending.Id);

        await Assert.ThrowsAsync<ConflictException>(() => f.Service.ApproveAsync(pending.Id));
        Assert.Equal(7m, await f.OnHandAsync(f.Rice));
    }
}

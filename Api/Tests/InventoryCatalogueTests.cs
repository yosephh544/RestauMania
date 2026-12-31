using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Inventory;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Inventory;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class InventoryCatalogueTests
{
    private sealed class Actor(Guid userId) : ICurrentUserService
    {
        public Guid? UserId => userId;
        public string Role => "Manager";
        public string? Phone => null;
        public bool IsAuthenticated => true;
        public bool HasPermission(string permission) => true;
    }

    private sealed record Fixture(
        RestaurantDbContext Db,
        InventoryCatalogService Service,
        InventoryCategory Category,
        UnitOfMeasure Kilogram,
        UnitOfMeasure Gram,
        UnitOfMeasure Sack,
        UnitOfMeasure Packet,
        InventoryLocation Main,
        InventoryLocation Kitchen);

    private static RestaurantDbContext Database(string name)
    {
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new RestaurantDbContext(options);
    }

    private static async Task<Fixture> SeedAsync(string key)
    {
        var db = Database(key);
        var category = new InventoryCategory { Id = Guid.NewGuid(), Name = "Dry Goods", IsActive = true, CreatedAt = DateTime.UtcNow };
        var kilogram = new UnitOfMeasure { Id = Guid.NewGuid(), Code = "KG", Name = "Kilogram", Kind = UnitKind.Weight, IsActive = true };
        var gram = new UnitOfMeasure { Id = Guid.NewGuid(), Code = "G", Name = "Gram", Kind = UnitKind.Weight, IsActive = true };
        var sack = new UnitOfMeasure { Id = Guid.NewGuid(), Code = "SACK", Name = "Sack", Kind = UnitKind.Weight, IsActive = true };
        var packet = new UnitOfMeasure { Id = Guid.NewGuid(), Code = "PACKET", Name = "Packet", Kind = UnitKind.Count, IsActive = true };
        var main = new InventoryLocation { Id = Guid.NewGuid(), Name = "Main Store", IsActive = true };
        var kitchen = new InventoryLocation { Id = Guid.NewGuid(), Name = "Kitchen", IsActive = true };

        db.RestaurantSettings.Add(new RestaurantSettings { Id = Guid.NewGuid() });
        db.InventoryCategories.Add(category);
        db.UnitsOfMeasure.AddRange(kilogram, gram, sack, packet);
        db.InventoryLocations.AddRange(main, kitchen);
        await db.SaveChangesAsync();

        var service = new InventoryCatalogService(db, new Actor(Guid.NewGuid()));
        return new Fixture(db, service, category, kilogram, gram, sack, packet, main, kitchen);
    }

    private static SaveInventoryItemRequest ItemRequest(Fixture f, string name = "Rice", string? sku = null) => new()
    {
        Name = name,
        Sku = sku,
        CategoryId = f.Category.Id,
        BaseUnitId = f.Kilogram.Id,
        MinQuantity = 5m,
        IsActive = true,
        Units =
        [
            new InventoryItemUnitInput { UnitId = f.Kilogram.Id, FactorToBase = 1m, IsDefaultPurchase = false },
            new InventoryItemUnitInput { UnitId = f.Sack.Id, FactorToBase = 5m, IsDefaultPurchase = true }
        ]
    };

    [Fact]
    public async Task CreateItem_AddsBaseUnitAndBalancesForEveryLocation()
    {
        var f = await SeedAsync("InventoryItem_" + Guid.NewGuid().ToString("N"));

        var created = await f.Service.CreateItemAsync(ItemRequest(f));

        Assert.Equal("KG", created.BaseUnitCode);
        Assert.Equal(2, created.Units.Count);
        var baseUnit = created.Units.Single(u => u.UnitId == f.Kilogram.Id);
        Assert.Equal(1m, baseUnit.FactorToBase);
        var sack = created.Units.Single(u => u.UnitId == f.Sack.Id);
        Assert.Equal(5m, sack.FactorToBase);
        Assert.True(sack.IsDefaultPurchase);

        var balances = await f.Db.InventoryBalances.Where(b => b.ItemId == created.Id).ToListAsync();
        Assert.Equal(2, balances.Count);
        Assert.All(balances, b => Assert.Equal(0m, b.Quantity));
    }

    [Fact]
    public async Task CreateItem_RejectsDuplicateSku()
    {
        var f = await SeedAsync("InventorySku_" + Guid.NewGuid().ToString("N"));

        await f.Service.CreateItemAsync(ItemRequest(f, "Rice", "SKU-1"));

        await Assert.ThrowsAsync<ConflictException>(() =>
            f.Service.CreateItemAsync(ItemRequest(f, "Beans", "SKU-1")));
    }

    [Fact]
    public async Task CreateItem_RejectsUnitOfDifferentKind()
    {
        var f = await SeedAsync("InventoryKind_" + Guid.NewGuid().ToString("N"));
        var request = ItemRequest(f);
        request.Units =
        [
            new InventoryItemUnitInput { UnitId = f.Kilogram.Id, FactorToBase = 1m },
            new InventoryItemUnitInput { UnitId = f.Packet.Id, FactorToBase = 5m }
        ];

        var error = await Assert.ThrowsAsync<ValidationException>(() => f.Service.CreateItemAsync(request));
        Assert.True(error.Errors!.ContainsKey("Units"));
    }

    [Fact]
    public async Task OpeningStock_ConvertsPurchaseUnitToBaseAndRecordsMovement()
    {
        var f = await SeedAsync("InventoryOpening_" + Guid.NewGuid().ToString("N"));
        var item = await f.Service.CreateItemAsync(ItemRequest(f));

        var balance = await f.Service.PostOpeningStockAsync(new OpeningStockRequest
        {
            ItemId = item.Id,
            LocationId = f.Main.Id,
            UnitId = f.Sack.Id,
            Quantity = 2m,
            UnitCost = 50m,
            Note = "Initial count"
        });

        Assert.Equal(10m, balance.Quantity);
        Assert.Equal(10m, balance.AverageCost);
        Assert.Equal(100m, balance.StockValue);
        Assert.Equal("Main Store", balance.LocationName);
        Assert.False(balance.IsLow);

        var movement = await f.Db.StockTransactions.SingleAsync();
        Assert.Equal(StockTransactionType.OpeningBalance, movement.Type);
        Assert.Equal(10m, movement.QuantityDelta);
        Assert.Equal(10m, movement.UnitCost);
        Assert.Equal("OpeningStock", movement.ReferenceType);
        Assert.Equal(f.Main.Id, movement.LocationId);
    }

    [Fact]
    public async Task OpeningStock_UsesWeightedAverageCost()
    {
        var f = await SeedAsync("InventoryAverage_" + Guid.NewGuid().ToString("N"));
        var item = await f.Service.CreateItemAsync(ItemRequest(f));

        await f.Service.PostOpeningStockAsync(new OpeningStockRequest
        {
            ItemId = item.Id, LocationId = f.Main.Id, UnitId = f.Kilogram.Id, Quantity = 10m, UnitCost = 10m
        });
        var balance = await f.Service.PostOpeningStockAsync(new OpeningStockRequest
        {
            ItemId = item.Id, LocationId = f.Main.Id, UnitId = f.Kilogram.Id, Quantity = 10m, UnitCost = 20m
        });

        Assert.Equal(20m, balance.Quantity);
        Assert.Equal(15m, balance.AverageCost);
        Assert.Equal(300m, balance.StockValue);
        Assert.False(balance.IsLow);
    }

    [Fact]
    public async Task OpeningStock_RejectsUnitNotConfiguredForItem()
    {
        var f = await SeedAsync("InventoryWrongUnit_" + Guid.NewGuid().ToString("N"));
        var item = await f.Service.CreateItemAsync(ItemRequest(f));

        var error = await Assert.ThrowsAsync<ValidationException>(() => f.Service.PostOpeningStockAsync(new OpeningStockRequest
        {
            ItemId = item.Id, LocationId = f.Main.Id, UnitId = f.Gram.Id, Quantity = 1m, UnitCost = 1m
        }));

        Assert.True(error.Errors!.ContainsKey("UnitId"));
    }

    [Fact]
    public async Task GetBalances_IsolatesLocationsAndComputesLowStock()
    {
        var f = await SeedAsync("InventoryBalances_" + Guid.NewGuid().ToString("N"));
        var item = await f.Service.CreateItemAsync(ItemRequest(f));
        await f.Service.PostOpeningStockAsync(new OpeningStockRequest
        {
            ItemId = item.Id, LocationId = f.Main.Id, UnitId = f.Kilogram.Id, Quantity = 3m, UnitCost = 4m
        });

        var main = await f.Service.GetBalancesAsync(new InventoryStockQuery { LocationId = f.Main.Id, LowOnly = true });
        var kitchen = await f.Service.GetBalancesAsync(new InventoryStockQuery { LocationId = f.Kitchen.Id });

        var row = Assert.Single(main);
        Assert.Equal(3m, row.Quantity);
        Assert.True(row.IsLow);
        Assert.Equal(12m, row.StockValue);

        Assert.All(kitchen, b => Assert.Equal(0m, b.Quantity));
        Assert.All(kitchen, b => Assert.True(b.IsLow));
    }

    [Fact]
    public async Task UpdateItem_DiffsUnitRowsInsteadOfRecreatingThem()
    {
        var f = await SeedAsync("InventoryUnitDiff_" + Guid.NewGuid().ToString("N"));
        var item = await f.Service.CreateItemAsync(ItemRequest(f));

        var before = await f.Db.InventoryItemUnits.AsNoTracking()
            .Where(u => u.ItemId == item.Id)
            .ToDictionaryAsync(u => u.UnitId, u => u.Id);

        var request = ItemRequest(f);
        request.Units =
        [
            new InventoryItemUnitInput { UnitId = f.Kilogram.Id, FactorToBase = 1m, IsDefaultPurchase = true }
        ];

        var updated = await f.Service.UpdateItemAsync(item.Id, request);

        var remaining = await f.Db.InventoryItemUnits.AsNoTracking()
            .Where(u => u.ItemId == item.Id)
            .ToListAsync();
        var row = Assert.Single(remaining);
        Assert.Equal(f.Kilogram.Id, row.UnitId);
        Assert.Equal(before[f.Kilogram.Id], row.Id);
        Assert.Single(updated.Units);
    }

    [Fact]
    public async Task UpdateItem_ChangesBaseUnitWhenItemHasNoStock()
    {
        var f = await SeedAsync("InventoryBaseChangeClean_" + Guid.NewGuid().ToString("N"));
        var item = await f.Service.CreateItemAsync(ItemRequest(f));

        var request = ItemRequest(f, "Egg");
        request.BaseUnitId = f.Gram.Id;
        request.Units =
        [
            new InventoryItemUnitInput { UnitId = f.Gram.Id, FactorToBase = 1m, IsDefaultPurchase = true }
        ];

        var updated = await f.Service.UpdateItemAsync(item.Id, request);

        Assert.Equal(f.Gram.Id, updated.BaseUnitId);
        var row = Assert.Single(await f.Db.InventoryItemUnits.AsNoTracking()
            .Where(u => u.ItemId == item.Id).ToListAsync());
        Assert.Equal(f.Gram.Id, row.UnitId);
        Assert.Equal(1m, row.FactorToBase);
    }

    [Fact]
    public async Task UpdateItem_RejectsBaseUnitChangeOnceStockExists()
    {
        var f = await SeedAsync("InventoryBaseChange_" + Guid.NewGuid().ToString("N"));
        var item = await f.Service.CreateItemAsync(ItemRequest(f));
        await f.Service.PostOpeningStockAsync(new OpeningStockRequest
        {
            ItemId = item.Id, LocationId = f.Main.Id, UnitId = f.Kilogram.Id, Quantity = 1m, UnitCost = 1m
        });

        var request = ItemRequest(f, item.Name);
        request.BaseUnitId = f.Gram.Id;
        request.Units =
        [
            new InventoryItemUnitInput { UnitId = f.Gram.Id, FactorToBase = 1m, IsDefaultPurchase = true }
        ];

        var error = await Assert.ThrowsAsync<ConflictException>(() => f.Service.UpdateItemAsync(item.Id, request));
        Assert.Contains("base unit", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}

using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Inventory;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

/// <summary>Stores the owner sets up: one per branch, one shared by several, or one for all.</summary>
public sealed class InventoryStoreTests
{
    private sealed class Actor : ICurrentUserService
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Role { get; set; } = Roles.Owner;
        public string? Phone => null;
        public bool IsAuthenticated => true;
        public HashSet<string> Denied { get; } = new();
        public bool HasPermission(string permission) => !Denied.Contains(permission);
    }

    private sealed class Numbers : IDailyNumberService
    {
        private int _next;
        public Task<string> NextOrderNumberAsync(CancellationToken ct = default) => Next("O");
        public Task<string> NextBillNumberAsync(CancellationToken ct = default) => Next("B");
        public Task<string> NextPurchaseNumberAsync(CancellationToken ct = default) => Next("P");
        public Task<string> NextTransferNumberAsync(CancellationToken ct = default) => Next("T");
        private Task<string> Next(string prefix) => Task.FromResult($"{prefix}-{++_next}");
    }

    private sealed class Fixture : IDisposable
    {
        public Guid Restaurant { get; } = Guid.NewGuid();
        public Guid Main { get; } = Guid.NewGuid();
        public Guid Bole { get; } = Guid.NewGuid();
        public Guid Foreign { get; } = Guid.NewGuid();
        public Guid Item { get; } = Guid.NewGuid();
        public Guid Unit { get; } = Guid.NewGuid();
        public Actor Actor { get; } = new();
        public TenantContext Tenant { get; } = new();
        public RestaurantDbContext Db { get; }
        public InventoryStoreService Stores { get; }
        public InventoryStockService Stock { get; }
        public InventoryCatalogService Catalog { get; }

        public Fixture()
        {
            var foreign = Guid.NewGuid();
            var category = Guid.NewGuid();
            Tenant.Set(Restaurant, Main, isSuperAdmin: false);
            Db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
                .UseInMemoryDatabase("Stores_" + Guid.NewGuid().ToString("N")).Options, Tenant);
            Stores = new InventoryStoreService(Db, Actor);
            Stock = new InventoryStockService(Db, Actor, new Numbers());
            Catalog = new InventoryCatalogService(Db, Actor);

            Db.Restaurants.AddRange(
                new Restaurant { Id = Restaurant, Name = "Test", Slug = "test", InventoryAllowed = true },
                new Restaurant { Id = foreign, Name = "Foreign", Slug = "foreign" });
            Db.Branches.AddRange(
                new Branch { Id = Main, RestaurantId = Restaurant, Name = "Main", Code = "MAIN" },
                new Branch { Id = Bole, RestaurantId = Restaurant, Name = "Bole", Code = "BOL" },
                new Branch { Id = Foreign, RestaurantId = foreign, Name = "Foreign", Code = "FOR" });
            Db.UnitsOfMeasure.Add(new UnitOfMeasure { Id = Unit, Code = "KG", Name = "Kilogram", Kind = UnitKind.Weight, IsActive = true });
            Db.InventoryCategories.Add(new InventoryCategory { Id = category, Name = "Dry", IsActive = true });
            Db.InventoryItems.Add(new InventoryItem
            {
                Id = Item, Name = "Rice", CategoryId = category, BaseUnitId = Unit, IsActive = true,
                Units = [new() { Id = Guid.NewGuid(), UnitId = Unit, FactorToBase = 1m, IsDefaultPurchase = true }]
            });
            Db.SaveChanges();
        }

        public void WorkIn(Guid branch) => Tenant.Set(Restaurant, branch, isSuperAdmin: false);

        public async Task<InventoryStoreDto> AddAsync(string name, params Guid[] branches)
            => (await Stores.CreateAsync(new SaveInventoryStoreRequest
            {
                Name = name, AllBranches = branches.Length == 0, BranchIds = [.. branches]
            })).Stores.Single(s => s.Name == name);

        public Task BuyAsync(Guid store, decimal quantity) => Stock.RecordPurchaseAsync(new RecordPurchaseRequest
        {
            LocationId = store,
            Lines = [new PurchaseLineInput { ItemId = Item, UnitId = Unit, Quantity = quantity, UnitCost = 10m }]
        });

        public void Dispose() => Db.Dispose();
    }

    private static SaveInventoryStoreRequest Save(InventoryStoreDto store) => new()
    {
        Name = store.Name, AllBranches = store.AllBranches, BranchIds = store.BranchIds, IsActive = store.IsActive
    };

    [Fact]
    public async Task OneStore_ServesOrdersAndPurchases()
    {
        using var f = new Fixture();
        await f.AddAsync("Store", f.Main);

        var store = Assert.Single(await f.Catalog.GetLocationsAsync());
        Assert.True(store.IsOrderStore && store.IsPurchaseStore);
        Assert.False(store.IsShared);

        f.WorkIn(f.Bole);
        Assert.Empty(await f.Catalog.GetLocationsAsync());
    }

    [Fact]
    public async Task SharedStore_HasOneBalanceForEveryBranch()
    {
        using var f = new Fixture();
        var shared = await f.AddAsync("Central");

        await f.BuyAsync(shared.Id, 4m);
        f.WorkIn(f.Bole);
        await f.BuyAsync(shared.Id, 6m);

        var row = Assert.Single(await f.Catalog.GetBalancesAsync(new InventoryStockQuery { LocationId = shared.Id }));
        Assert.Equal(10m, row.Quantity);
        Assert.True(Assert.Single(await f.Catalog.GetLocationsAsync()).IsShared);

        var purchases = await f.Stock.GetPurchasesAsync(new PurchasesQuery());
        Assert.Equal(["Bole", "Main"], purchases.Data.Select(p => p.BranchName).Order());
    }

    [Fact]
    public async Task SeparateStores_AreHiddenFromOtherBranches()
    {
        using var f = new Fixture();
        var main = await f.AddAsync("Main Store", f.Main);
        var bole = await f.AddAsync("Bole Store", f.Bole);
        await f.BuyAsync(main.Id, 4m);

        f.WorkIn(f.Bole);
        Assert.Equal(bole.Id, Assert.Single(await f.Catalog.GetLocationsAsync()).Id);
        Assert.Empty((await f.Stock.GetPurchasesAsync(new PurchasesQuery())).Data);
        await Assert.ThrowsAnyAsync<AppException>(() => f.BuyAsync(main.Id, 1m));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            f.Catalog.GetBalancesAsync(new InventoryStockQuery { LocationId = main.Id }));
    }

    [Fact]
    public async Task EachBranch_ChoosesItsOwnStoresForOrdersAndPurchases()
    {
        using var f = new Fixture();
        var central = await f.AddAsync("Central");
        var kitchen = await f.AddAsync("Bole Kitchen", f.Bole);

        await f.Stores.SetBranchStoresAsync(f.Bole, new SetBranchStoresRequest { OrderStoreId = kitchen.Id, PurchaseStoreId = central.Id });

        Assert.Equal(central.Id, (await BranchStores.ForOrdersAsync(f.Db, default))!.Id);
        f.WorkIn(f.Bole);
        Assert.Equal(kitchen.Id, (await BranchStores.ForOrdersAsync(f.Db, default))!.Id);
        Assert.Equal(central.Id, (await BranchStores.ForPurchasesAsync(f.Db, default))!.Id);

        await Assert.ThrowsAsync<ValidationException>(() => f.Stores.SetBranchStoresAsync(f.Main,
            new SetBranchStoresRequest { OrderStoreId = kitchen.Id, PurchaseStoreId = central.Id }));
    }

    [Fact]
    public async Task StoreInUseOrHoldingStock_CannotBeTakenAway()
    {
        using var f = new Fixture();
        var first = await f.AddAsync("First", f.Main);
        var second = await f.AddAsync("Second", f.Main);

        var move = Save(first);
        move.BranchIds = [f.Bole];
        var inUse = await Assert.ThrowsAsync<ConflictException>(() => f.Stores.UpdateAsync(first.Id, move));
        Assert.Contains("Main uses First", inUse.Message);

        await f.BuyAsync(second.Id, 1m);
        var off = Save(second);
        off.IsActive = false;
        var holding = await Assert.ThrowsAsync<ConflictException>(() => f.Stores.UpdateAsync(second.Id, off));
        Assert.Contains("still holds stock", holding.Message);
    }

    [Fact]
    public async Task Update_RenamesAndSharesAStore()
    {
        using var f = new Fixture();
        var store = await f.AddAsync("First", f.Main);

        var request = Save(store);
        request.Name = "Central";
        request.BranchIds = [f.Main, f.Bole];
        var saved = Assert.Single((await f.Stores.UpdateAsync(store.Id, request)).Stores);

        Assert.Equal("Central", saved.Name);
        Assert.Equal(2, saved.BranchIds.Count);
        await Assert.ThrowsAsync<ConflictException>(() => f.AddAsync("Central"));
    }

    [Fact]
    public async Task ForeignBranch_IsRefused()
    {
        using var f = new Fixture();
        await Assert.ThrowsAsync<ValidationException>(() => f.AddAsync("Store", f.Foreign));
        await Assert.ThrowsAsync<ValidationException>(() => f.Stores.CreateAsync(new SaveInventoryStoreRequest { Name = "Store" }));
        await Assert.ThrowsAsync<NotFoundException>(() => f.Stores.SetBranchStoresAsync(f.Foreign, new SetBranchStoresRequest()));
    }

    [Fact]
    public async Task Manager_SeesOwnBranchesButCannotChangeStores()
    {
        using var f = new Fixture();
        await f.AddAsync("Main Store", f.Main);
        var bole = await f.AddAsync("Bole Store", f.Bole);

        f.Actor.Role = Roles.Manager;
        f.Actor.Denied.Add(Permissions.SettingsInventoryManage);
        f.WorkIn(f.Bole);
        var setup = await f.Stores.GetAsync();

        Assert.False(setup.CanEdit);
        Assert.Equal(bole.Id, Assert.Single(setup.Stores).Id);
        Assert.Equal("Bole", Assert.Single(setup.Branches).BranchName);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.AddAsync("Other", f.Bole));
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Stores.UpdateAsync(bole.Id, Save(bole)));
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Stores.SetBranchStoresAsync(f.Bole,
            new SetBranchStoresRequest { OrderStoreId = bole.Id, PurchaseStoreId = bole.Id }));
    }

    [Fact]
    public async Task ManagerGrantedStoreSetup_SeesAllBranchesAndCanChangeStores()
    {
        using var f = new Fixture();
        await f.AddAsync("Main Store", f.Main);
        var bole = await f.AddAsync("Bole Store", f.Bole);

        f.Actor.Role = Roles.Manager;
        f.WorkIn(f.Bole);
        var setup = await f.Stores.GetAsync();

        Assert.True(setup.CanEdit);
        Assert.Equal(2, setup.Stores.Count);
        Assert.Equal(2, setup.Branches.Count);
        var central = await f.AddAsync("Central");
        await f.Stores.SetBranchStoresAsync(f.Bole, new SetBranchStoresRequest
        {
            OrderStoreId = central.Id, PurchaseStoreId = bole.Id
        });
    }

    [Fact]
    public async Task NewBranch_GetsItsOwnStoreUnlessOneServesAll()
    {
        using var f = new Fixture();
        await BranchStores.AddForNewBranchAsync(f.Db, f.Restaurant, f.Bole, "Bole Store", default);
        await f.Db.SaveChangesAsync();
        var store = Assert.Single((await f.Stores.GetAsync()).Stores);
        Assert.Equal([f.Bole], store.BranchIds);

        await f.AddAsync("Central");
        await BranchStores.AddForNewBranchAsync(f.Db, f.Restaurant, f.Main, "Main Store", default);
        await f.Db.SaveChangesAsync();
        Assert.Equal(2, (await f.Stores.GetAsync()).Stores.Count);
    }
}

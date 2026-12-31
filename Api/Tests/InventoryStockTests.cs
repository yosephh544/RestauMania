using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Inventory;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Inventory;
using Xunit;

namespace RestaurantManagement.Tests;

public class InventoryStockTests
{
    private sealed class Actor : ICurrentUserService
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Role => "Storekeeper";
        public string? Phone => null;
        public bool IsAuthenticated => true;
        public bool HasPermission(string permission) => true;
    }

    private sealed class Numbers : IDailyNumberService
    {
        public int Purchases { get; private set; }
        public int Transfers { get; private set; }

        public Task<string> NextOrderNumberAsync(CancellationToken ct = default)
            => Task.FromResult("O-TEST");

        public Task<string> NextBillNumberAsync(CancellationToken ct = default)
            => Task.FromResult("B-TEST");

        public Task<string> NextPurchaseNumberAsync(CancellationToken ct = default)
            => Task.FromResult($"P-TEST-{++Purchases:000}");

        public Task<string> NextTransferNumberAsync(CancellationToken ct = default)
            => Task.FromResult($"T-TEST-{++Transfers:000}");
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public RestaurantDbContext Db { get; } = new(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase("InventoryStock_" + Guid.NewGuid().ToString("N")).Options);

        public Numbers Numbers { get; } = new();
        public InventoryStockService Service { get; }
        public InventoryCatalogService Catalog { get; }

        public Guid KilogramId { get; } = Guid.NewGuid();
        public Guid SackId { get; } = Guid.NewGuid();
        public Guid GramId { get; } = Guid.NewGuid();
        public Guid MainId { get; } = Guid.NewGuid();
        public Guid KitchenId { get; } = Guid.NewGuid();
        public Guid ItemId { get; } = Guid.NewGuid();
        public Guid CategoryId { get; } = Guid.NewGuid();

        public Fixture()
        {
            var actor = new Actor();
            Service = new InventoryStockService(Db, actor, Numbers);
            Catalog = new InventoryCatalogService(Db, actor);

            Db.UnitsOfMeasure.AddRange(
                new UnitOfMeasure { Id = KilogramId, Code = "KG", Name = "Kilogram", Kind = UnitKind.Weight, IsActive = true },
                new UnitOfMeasure { Id = SackId, Code = "SACK", Name = "Sack", Kind = UnitKind.Weight, IsActive = true },
                new UnitOfMeasure { Id = GramId, Code = "G", Name = "Gram", Kind = UnitKind.Weight, IsActive = true });
            Db.InventoryLocations.AddRange(
                new InventoryLocation { Id = MainId, Name = "Main Store", IsActive = true, SortOrder = 1 },
                new InventoryLocation { Id = KitchenId, Name = "Kitchen", IsActive = true, SortOrder = 2 });
            Db.InventoryCategories.Add(new InventoryCategory { Id = CategoryId, Name = "Dry Goods", IsActive = true });
            Db.InventoryItems.Add(new InventoryItem
            {
                Id = ItemId,
                Name = "Rice",
                CategoryId = CategoryId,
                BaseUnitId = KilogramId,
                MinQuantity = 2m,
                IsActive = true,
                Units = new List<InventoryItemUnit>
                {
                    new() { Id = Guid.NewGuid(), UnitId = KilogramId, FactorToBase = 1m, IsDefaultPurchase = true },
                    new() { Id = Guid.NewGuid(), UnitId = SackId, FactorToBase = 5m }
                }
            });

            Db.SaveChanges();
        }

        public Task<InventoryBalance> BalanceAsync(Guid locationId)
            => Db.InventoryBalances.AsNoTracking()
                .FirstAsync(b => b.ItemId == ItemId && b.LocationId == locationId);

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
        }
    }

    private static RecordPurchaseRequest Purchase(Guid locationId, Guid unitId, decimal quantity, decimal unitCost)
        => new()
        {
            LocationId = locationId,
            Lines = new List<PurchaseLineInput>
            {
                new() { ItemId = Guid.NewGuid(), UnitId = unitId, Quantity = quantity, UnitCost = unitCost }
            }
        };

    [Fact]
    public async Task RecordPurchase_UsesWeightedAverageAcrossReceipts()
    {
        await using var fixture = new Fixture();
        var first = Purchase(fixture.MainId, fixture.SackId, 2m, 100m);
        first.Lines[0].ItemId = fixture.ItemId;

        var receipt = await fixture.Service.RecordPurchaseAsync(first);

        Assert.StartsWith("P-TEST-", receipt.Reference);
        Assert.Equal(200m, receipt.TotalCost);
        Assert.Equal(10m, receipt.Lines[0].QuantityInBase);
        Assert.Equal(20m, receipt.Lines[0].CostPerBaseUnit);

        var balance = await fixture.BalanceAsync(fixture.MainId);
        Assert.Equal(10m, balance.Quantity);
        Assert.Equal(20m, balance.AverageCost);

        var second = Purchase(fixture.MainId, fixture.SackId, 1m, 150m);
        second.Lines[0].ItemId = fixture.ItemId;
        await fixture.Service.RecordPurchaseAsync(second);

        balance = await fixture.BalanceAsync(fixture.MainId);
        Assert.Equal(15m, balance.Quantity);
        Assert.Equal(23.3333m, balance.AverageCost);

        var movements = await fixture.Db.StockTransactions
            .Where(t => t.ItemId == fixture.ItemId)
            .OrderBy(t => t.CreatedAt)
            .ToListAsync();
        Assert.Equal(2, movements.Count);
        Assert.All(movements, m => Assert.Equal(StockTransactionType.Purchase, m.Type));
        Assert.All(movements, m => Assert.Equal("Purchase", m.ReferenceType));
        Assert.Equal(15m, movements.Sum(m => m.QuantityDelta));
    }

    [Fact]
    public async Task RecordPurchase_RejectsUnitNotConfiguredForItem()
    {
        await using var fixture = new Fixture();
        var request = Purchase(fixture.MainId, fixture.GramId, 500m, 1m);
        request.Lines[0].ItemId = fixture.ItemId;

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => fixture.Service.RecordPurchaseAsync(request));

        Assert.True(error.Errors!.ContainsKey("Lines"));
    }

    [Fact]
    public async Task RecordPurchase_RejectsZeroQuantity()
    {
        await using var fixture = new Fixture();
        var request = Purchase(fixture.MainId, fixture.KilogramId, 0m, 10m);
        request.Lines[0].ItemId = fixture.ItemId;

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => fixture.Service.RecordPurchaseAsync(request));

        Assert.True(error.Errors!.ContainsKey("Lines"));
    }

    [Fact]
    public async Task CreateTransfer_MovesStockAndCostToDestination()
    {
        await using var fixture = new Fixture();
        SeedSourceBalance(fixture, 10m, 20m);

        var transfer = await fixture.Service.CreateTransferAsync(new CreateTransferRequest
        {
            FromLocationId = fixture.MainId,
            ToLocationId = fixture.KitchenId,
            Lines = new List<TransferLineInput>
            {
                new() { ItemId = fixture.ItemId, UnitId = fixture.KilogramId, Quantity = 2m }
            }
        });

        Assert.StartsWith("T-TEST-", transfer.Reference);
        Assert.Equal(40m, transfer.TotalCost);
        Assert.Equal("Main Store", transfer.FromLocationName);
        Assert.Equal("Kitchen", transfer.ToLocationName);

        var source = await fixture.BalanceAsync(fixture.MainId);
        var destination = await fixture.BalanceAsync(fixture.KitchenId);
        Assert.Equal(8m, source.Quantity);
        Assert.Equal(2m, destination.Quantity);
        Assert.Equal(20m, destination.AverageCost);

        var movements = await fixture.Db.StockTransactions
            .Where(t => t.ReferenceId == transfer.Id)
            .ToListAsync();
        Assert.Equal(2, movements.Count);
        Assert.Contains(movements, m =>
            m.Type == StockTransactionType.TransferOut &&
            m.LocationId == fixture.MainId && m.QuantityDelta == -2m);
        Assert.Contains(movements, m =>
            m.Type == StockTransactionType.TransferIn &&
            m.LocationId == fixture.KitchenId && m.QuantityDelta == 2m);
    }

    [Fact]
    public async Task CreateTransfer_RejectsInsufficientStock()
    {
        await using var fixture = new Fixture();
        SeedSourceBalance(fixture, 10m, 20m);

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            fixture.Service.CreateTransferAsync(new CreateTransferRequest
            {
                FromLocationId = fixture.MainId,
                ToLocationId = fixture.KitchenId,
                Lines = new List<TransferLineInput>
                {
                    new() { ItemId = fixture.ItemId, UnitId = fixture.KilogramId, Quantity = 11m }
                }
            }));

        Assert.True(error.Errors!.ContainsKey("Lines"));
        Assert.Contains("Not enough", error.Errors["Lines"][0]);
    }

    [Fact]
    public async Task CreateTransfer_RejectsSameLocation()
    {
        await using var fixture = new Fixture();

        var error = await Assert.ThrowsAsync<ValidationException>(() =>
            fixture.Service.CreateTransferAsync(new CreateTransferRequest
            {
                FromLocationId = fixture.MainId,
                ToLocationId = fixture.MainId,
                Lines = new List<TransferLineInput>
                {
                    new() { ItemId = fixture.ItemId, UnitId = fixture.KilogramId, Quantity = 1m }
                }
            }));

        Assert.True(error.Errors!.ContainsKey("ToLocationId"));
    }

    [Fact]
    public async Task GetPurchases_PagesAndFiltersBySearch()
    {
        await using var fixture = new Fixture();
        for (var i = 0; i < 3; i++)
        {
            var request = Purchase(fixture.MainId, fixture.KilogramId, 1m, 10m);
            request.Lines[0].ItemId = fixture.ItemId;
            request.Note = i == 2 ? "special delivery" : null;
            await fixture.Service.RecordPurchaseAsync(request);
        }

        var page = await fixture.Service.GetPurchasesAsync(new PurchasesQuery { Page = 1, PageSize = 2 });
        Assert.Equal(3, page.Pagination.TotalCount);
        Assert.Equal(2, page.Data.Count);

        var search = await fixture.Service.GetPurchasesAsync(new PurchasesQuery { Search = "special" });
        Assert.Single(search.Data);
    }

    [Fact]
    public async Task GetTransfers_PagesByLocation()
    {
        await using var fixture = new Fixture();
        SeedSourceBalance(fixture, 10m, 20m);

        await fixture.Service.CreateTransferAsync(new CreateTransferRequest
        {
            FromLocationId = fixture.MainId,
            ToLocationId = fixture.KitchenId,
            Lines = new List<TransferLineInput>
            {
                new() { ItemId = fixture.ItemId, UnitId = fixture.KilogramId, Quantity = 1m }
            }
        });

        var result = await fixture.Service.GetTransfersAsync(new TransfersQuery
        {
            FromLocationId = fixture.MainId
        });

        Assert.Single(result.Data);
        Assert.Equal("Kitchen", result.Data[0].ToLocationName);
    }

    private static void SeedSourceBalance(Fixture fixture, decimal quantity, decimal averageCost)
    {
        fixture.Db.InventoryBalances.Add(new InventoryBalance
        {
            Id = Guid.NewGuid(),
            ItemId = fixture.ItemId,
            LocationId = fixture.MainId,
            Quantity = quantity,
            AverageCost = averageCost,
            UpdatedAt = DateTime.UtcNow
        });
        fixture.Db.SaveChanges();
    }
}

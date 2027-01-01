using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Dtos.Stations;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Inventory;
using RestaurantManagement.Implementation.Services.Orders;
using RestaurantManagement.Implementation.Services.Stations;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Billing;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Billing;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Models.Menu;
using RestaurantManagement.Infrustructure.Models.Orders;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

public class InventoryRecipeTests
{
    private sealed class Actor : ICurrentUserService
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Role => "Manager";
        public string? Phone => null;
        public bool IsAuthenticated => true;
        public bool CanViewMargin { get; init; } = true;
        public bool HasPermission(string permission)
            => permission != Permissions.InventoryMarginView || CanViewMargin;
    }

    private sealed class Numbers : IDailyNumberService
    {
        public Task<string> NextOrderNumberAsync(CancellationToken ct = default) => Task.FromResult("O-RECIPE");
        public Task<string> NextBillNumberAsync(CancellationToken ct = default) => Task.FromResult("B-RECIPE");
        public Task<string> NextPurchaseNumberAsync(CancellationToken ct = default) => Task.FromResult("P-RECIPE");
        public Task<string> NextTransferNumberAsync(CancellationToken ct = default) => Task.FromResult("T-RECIPE");
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public RestaurantDbContext Db { get; } = new(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase("InventoryRecipe_" + Guid.NewGuid().ToString("N")).Options);

        public Guid KilogramId { get; } = Guid.NewGuid();
        public Guid RestaurantId { get; } = Guid.NewGuid();
        public Guid BranchId { get; } = Guid.NewGuid();
        public Guid MainId { get; } = Guid.NewGuid();
        public Guid KitchenId { get; } = Guid.NewGuid();
        public Guid RiceId { get; } = Guid.NewGuid();
        public Guid SaltId { get; } = Guid.NewGuid();
        public Guid CategoryId { get; } = Guid.NewGuid();
        public Guid MenuItemId { get; } = Guid.NewGuid();
        public Guid MenuCategoryId { get; } = Guid.NewGuid();
        public Guid WaiterId { get; } = Guid.NewGuid();
        public Guid SessionId { get; } = Guid.NewGuid();
        public Guid OrderId { get; } = Guid.NewGuid();
        public Guid OrderItemId { get; } = Guid.NewGuid();
        public Guid BalanceId { get; } = Guid.NewGuid();
        public Guid SaltBalanceId { get; } = Guid.NewGuid();

        public RestaurantSettings Settings { get; }
        public InventoryConsumptionService Consumption { get; }
        public InventoryRecipeService Recipes { get; }
        public StationService Station { get; }
        public OrderService Orders { get; }

        public Fixture(bool blockNegative = false,
            decimal riceBalance = 10m, decimal riceCost = 20m, bool inventoryAllowed = true,
            bool canViewMargin = true)
        {
            Settings = new RestaurantSettings
            {
                Id = Guid.NewGuid(),
                BranchId = BranchId,
                InventoryBlockNegativeStock = blockNegative,
                InventoryOrderStoreId = KitchenId
            };

            Db.Restaurants.Add(new Restaurant
            {
                Id = RestaurantId, Name = "Test Restaurant", Slug = "test-restaurant",
                IsActive = true, InventoryAllowed = inventoryAllowed
            });
            Db.Branches.Add(new Branch
            {
                Id = BranchId, RestaurantId = RestaurantId, Name = "Main", Code = "MAIN", IsActive = true
            });

            Db.UnitsOfMeasure.Add(new UnitOfMeasure
            {
                Id = KilogramId, Code = "KG", Name = "Kilogram", Kind = UnitKind.Weight, IsActive = true
            });
            Db.InventoryLocations.AddRange(
                new InventoryLocation { Id = MainId, Name = "Main Store", IsActive = true, SortOrder = 1 },
                new InventoryLocation { Id = KitchenId, Name = "Kitchen", IsActive = true, SortOrder = 2 });
            Db.InventoryCategories.Add(new InventoryCategory { Id = CategoryId, Name = "Dry Goods", IsActive = true });
            Db.InventoryItems.AddRange(
                new InventoryItem
                {
                    Id = RiceId, Name = "Rice", CategoryId = CategoryId, BaseUnitId = KilogramId, IsActive = true
                },
                new InventoryItem
                {
                    Id = SaltId, Name = "Salt", CategoryId = CategoryId, BaseUnitId = KilogramId, IsActive = true
                });
            Db.InventoryBalances.AddRange(
                new InventoryBalance
                {
                    Id = BalanceId, ItemId = RiceId, LocationId = KitchenId,
                    Quantity = riceBalance, AverageCost = riceCost, UpdatedAt = DateTime.UtcNow
                },
                new InventoryBalance
                {
                    Id = SaltBalanceId, ItemId = SaltId, LocationId = KitchenId,
                    Quantity = 5m, AverageCost = 10m, UpdatedAt = DateTime.UtcNow
                });

            var waiter = new User { Id = WaiterId, FullName = "Test waiter", Username = "recipe_waiter", IsActive = true };
            var menuCategory = new MenuCategory { Id = MenuCategoryId, Name = "Food", DisplayOrder = 1 };
            var dish = new MenuItem
            {
                Id = MenuItemId, Name = "Rice bowl", CategoryId = MenuCategoryId, Category = menuCategory,
                UnitPrice = 80m, TaxRate = 15m, IsAvailable = true
            };
            var session = new DiningSession { Id = SessionId, WaiterId = WaiterId, Waiter = waiter, Status = DiningSessionStatus.Active };
            var order = new Order
            {
                Id = OrderId, OrderNumber = "TEST-RECIPE", OrderType = OrderType.Takeaway, TableNumber = "Takeaway",
                WaiterId = WaiterId, Waiter = waiter, DiningSessionId = SessionId, DiningSession = session,
                OrderStatus = OrderStatus.Pending, PaymentStatus = PaymentStatus.Unpaid, CreatedAt = DateTime.UtcNow,
                OrderItems = new List<OrderItem>
                {
                    new()
                    {
                        Id = OrderItemId, MenuItemId = MenuItemId, MenuItem = dish, Quantity = 2,
                        UnitPrice = 80m, TaxRate = 15m, ItemStatus = OrderItemStatus.Active,
                        PreparationStation = PreparationStation.Kitchen, CreatedAt = DateTime.UtcNow
                    }
                }
            };
            Db.MenuCategories.Add(menuCategory);
            Db.MenuItems.Add(dish);
            Db.Users.Add(waiter);
            Db.DiningSessions.Add(session);
            Db.Orders.Add(order);
            Db.RestaurantSettings.Add(Settings);
            Db.MenuItemRecipeLines.Add(new MenuItemRecipeLine
            {
                Id = Guid.NewGuid(), MenuItemId = MenuItemId, InventoryItemId = RiceId,
                QuantityInBase = 0.25m, CreatedAt = DateTime.UtcNow
            });
            Db.SaveChanges();
            Db.ChangeTracker.Clear();

            var actor = new Actor { CanViewMargin = canViewMargin };
            Consumption = new InventoryConsumptionService(Db, actor);
            Recipes = new InventoryRecipeService(Db, actor);
            Orders = new OrderService(Db, actor, new Numbers());
            Station = new StationService(Db, actor, Orders, Consumption);
        }

        public async Task<Order> LoadOrderAsync()
            => await Db.Orders.Include(o => o.OrderItems).SingleAsync(o => o.Id == OrderId);

        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private static async Task<decimal> KitchenQuantityAsync(Fixture fixture, Guid itemId)
        => (await fixture.Db.InventoryBalances.AsNoTracking()
            .SingleAsync(b => b.ItemId == itemId && b.LocationId == fixture.KitchenId)).Quantity;

    private static async Task<int> ConsumptionCountAsync(Fixture fixture)
        => await fixture.Db.StockTransactions.AsNoTracking()
            .CountAsync(t => t.Type == StockTransactionType.Consumption);

    [Fact]
    public async Task StageConsumption_DeductsRecipeQuantityFromKitchenAndSnapshotsCost()
    {
        await using var fixture = new Fixture();
        var order = await fixture.LoadOrderAsync();

        await fixture.Consumption.StageConsumptionAsync(order, order.OrderItems.ToList());
        await fixture.Db.SaveChangesAsync();

        Assert.Equal(9.5m, await KitchenQuantityAsync(fixture, fixture.RiceId));
        var movement = await fixture.Db.StockTransactions.AsNoTracking()
            .SingleAsync(t => t.Type == StockTransactionType.Consumption);
        Assert.Equal(-0.5m, movement.QuantityDelta);
        Assert.Equal(20m, movement.UnitCost);
        Assert.Equal("OrderItem", movement.ReferenceType);
        Assert.Equal(fixture.OrderItemId, movement.ReferenceId);
        Assert.Equal("TEST-RECIPE", movement.Note);
        Assert.Equal("Kitchen", (await fixture.Db.InventoryLocations.AsNoTracking()
            .SingleAsync(l => l.Id == movement.LocationId)).Name);
    }

    [Fact]
    public async Task StageConsumption_IsIdempotentForAlreadyConsumedItems()
    {
        await using var fixture = new Fixture();
        var order = await fixture.LoadOrderAsync();
        await fixture.Consumption.StageConsumptionAsync(order, order.OrderItems.ToList());
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();

        order = await fixture.LoadOrderAsync();
        await fixture.Consumption.StageConsumptionAsync(order, order.OrderItems.ToList());
        await fixture.Db.SaveChangesAsync();

        Assert.Equal(1, await ConsumptionCountAsync(fixture));
        Assert.Equal(9.5m, await KitchenQuantityAsync(fixture, fixture.RiceId));
    }

    [Fact]
    public async Task BlockNegativeStock_RejectsPreparationAndLeavesStockUntouched()
    {
        await using var fixture = new Fixture(blockNegative: true, riceBalance: 0.4m);
        var order = await fixture.LoadOrderAsync();

        var exception = await Assert.ThrowsAsync<ValidationException>(
            () => fixture.Consumption.StageConsumptionAsync(order, order.OrderItems.ToList()));

        Assert.Contains("Stock", exception.Errors!.Keys);
        Assert.Contains("Rice", exception.Errors!["Stock"].Single());
        Assert.Equal(0.4m, await KitchenQuantityAsync(fixture, fixture.RiceId));
        Assert.Equal(0, await ConsumptionCountAsync(fixture));
    }

    [Fact]
    public async Task WarnOnlyMode_RecordsNegativeBalance()
    {
        await using var fixture = new Fixture(blockNegative: false, riceBalance: 0.1m);
        var order = await fixture.LoadOrderAsync();

        var warning = Assert.Single(await fixture.Consumption.StageConsumptionAsync(order, order.OrderItems.ToList()));
        await fixture.Db.SaveChangesAsync();

        Assert.True(warning.IsShort);
        Assert.Equal(("Rice", "Kitchen", 0.1m, 0.5m), (warning.ItemName, warning.StoreName, warning.Available, warning.Required));
        Assert.Equal(-0.4m, await KitchenQuantityAsync(fixture, fixture.RiceId));
        Assert.Equal(1, await ConsumptionCountAsync(fixture));
    }

    [Fact]
    public async Task StartingATicket_WarnsOnlyWhenItReachesTheMinimum()
    {
        await using var fixture = new Fixture(riceBalance: 2m);
        (await fixture.Db.InventoryItems.SingleAsync(i => i.Id == fixture.RiceId)).MinQuantity = 1.5m;
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();

        var response = await fixture.Station.UpdateOrderStatusAsync(PreparationStation.Kitchen, fixture.OrderId,
            new UpdateStationOrderStatusRequest { Status = "PREPARING" });
        Assert.False(Assert.Single(response.StockWarnings).IsShort);

        // Finishing the same ticket takes no more stock, so it does not warn again.
        response = await fixture.Station.UpdateOrderStatusAsync(PreparationStation.Kitchen, fixture.OrderId,
            new UpdateStationOrderStatusRequest { Status = "READY" });
        Assert.Empty(response.StockWarnings);
    }

    [Fact]
    public async Task RestaurantModuleWithdrawn_LeavesStockUntouched()
    {
        await using var fixture = new Fixture(inventoryAllowed: false);
        var order = await fixture.LoadOrderAsync();

        await fixture.Consumption.StageConsumptionAsync(order, order.OrderItems.ToList());
        await fixture.Db.SaveChangesAsync();

        Assert.Equal(10m, await KitchenQuantityAsync(fixture, fixture.RiceId));
        Assert.Equal(0, await ConsumptionCountAsync(fixture));
    }

    [Fact]
    public async Task MenuItemsWithoutRecipe_ConsumeNothing()
    {
        await using var fixture = new Fixture();
        fixture.Db.MenuItemRecipeLines.RemoveRange(fixture.Db.MenuItemRecipeLines);
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();
        var order = await fixture.LoadOrderAsync();

        await fixture.Consumption.StageConsumptionAsync(order, order.OrderItems.ToList());
        await fixture.Db.SaveChangesAsync();

        Assert.Equal(10m, await KitchenQuantityAsync(fixture, fixture.RiceId));
        Assert.Equal(0, await ConsumptionCountAsync(fixture));
    }

    [Fact]
    public async Task StartingPreparationFromStationDeductsAndBlocksWhenShort()
    {
        await using var fixture = new Fixture(blockNegative: true);
        var response = await fixture.Station.UpdateItemStatusAsync(PreparationStation.Kitchen, fixture.OrderId,
            fixture.OrderItemId, new UpdateStationOrderStatusRequest { Status = "PREPARING" });

        Assert.Equal("PREPARING", response.OrderStatus);
        Assert.Equal(9.5m, await KitchenQuantityAsync(fixture, fixture.RiceId));
        Assert.Equal(1, await ConsumptionCountAsync(fixture));

        fixture.Db.ChangeTracker.Clear();
        var balance = await fixture.Db.InventoryBalances.SingleAsync(b => b.ItemId == fixture.RiceId && b.LocationId == fixture.KitchenId);
        balance.Quantity = 0.1m;
        var secondItem = new OrderItem
        {
            Id = Guid.NewGuid(), OrderId = fixture.OrderId, MenuItemId = fixture.MenuItemId, Quantity = 4,
            UnitPrice = 80m, TaxRate = 15m, ItemStatus = OrderItemStatus.Active,
            PreparationStation = PreparationStation.Kitchen, CreatedAt = DateTime.UtcNow
        };
        fixture.Db.OrderItems.Add(secondItem);
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();

        await Assert.ThrowsAsync<ValidationException>(() =>
            fixture.Station.UpdateItemStatusAsync(PreparationStation.Kitchen, fixture.OrderId,
                secondItem.Id, new UpdateStationOrderStatusRequest { Status = "PREPARING" }));

        fixture.Db.ChangeTracker.Clear();
        var untouched = await fixture.Db.OrderItems.AsNoTracking().SingleAsync(i => i.Id == secondItem.Id);
        Assert.Null(untouched.PreparingAt);
        Assert.Equal(0.1m, await KitchenQuantityAsync(fixture, fixture.RiceId));
    }

    [Fact]
    public async Task SaveRecipe_ReplacesLinesAndComputesEstimatedCost()
    {
        await using var fixture = new Fixture();

        var saved = await fixture.Recipes.SaveRecipeAsync(fixture.MenuItemId, new SaveRecipeRequest
        {
            Lines = new List<RecipeLineInput>
            {
                new() { InventoryItemId = fixture.SaltId, QuantityInBase = 0.012m }
            }
        });

        Assert.True(saved.HasRecipe);
        Assert.Equal(1, saved.LineCount);
        Assert.Equal("Salt", Assert.Single(saved.Lines).ItemName);
        Assert.Equal("KG", saved.Lines[0].BaseUnitCode);
        Assert.Equal(0.12m, saved.EstimatedCost);
        Assert.Equal(80m, saved.MenuItemPrice);
        var stored = await fixture.Db.MenuItemRecipeLines.AsNoTracking()
            .Where(l => l.MenuItemId == fixture.MenuItemId).ToListAsync();
        var line = Assert.Single(stored);
        Assert.Equal(fixture.SaltId, line.InventoryItemId);
        Assert.Equal(0.012m, line.QuantityInBase);
    }

    [Fact]
    public async Task SaveRecipe_RejectsDuplicateIngredients()
    {
        await using var fixture = new Fixture();
        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            fixture.Recipes.SaveRecipeAsync(fixture.MenuItemId, new SaveRecipeRequest
            {
                Lines = new List<RecipeLineInput>
                {
                    new() { InventoryItemId = fixture.RiceId, QuantityInBase = 0.1m },
                    new() { InventoryItemId = fixture.RiceId, QuantityInBase = 0.2m }
                }
            }));
        Assert.Contains("Lines", exception.Errors!.Keys);
    }

    [Fact]
    public async Task SaveRecipe_RejectsInactiveIngredientsAndNonPositiveQuantity()
    {
        await using var fixture = new Fixture();
        var salt = await fixture.Db.InventoryItems.SingleAsync(i => i.Id == fixture.SaltId);
        salt.IsActive = false;
        await fixture.Db.SaveChangesAsync();

        var inactive = await Assert.ThrowsAsync<ValidationException>(() =>
            fixture.Recipes.SaveRecipeAsync(fixture.MenuItemId, new SaveRecipeRequest
            {
                Lines = new List<RecipeLineInput>
                {
                    new() { InventoryItemId = fixture.SaltId, QuantityInBase = 0.1m }
                }
            }));
        Assert.Contains("Lines", inactive.Errors!.Keys);

        var zero = await Assert.ThrowsAsync<ValidationException>(() =>
            fixture.Recipes.SaveRecipeAsync(fixture.MenuItemId, new SaveRecipeRequest
            {
                Lines = new List<RecipeLineInput>
                {
                    new() { InventoryItemId = fixture.RiceId, QuantityInBase = 0m }
                }
            }));
        Assert.Contains("Lines", zero.Errors!.Keys);
    }

    [Fact]
    public async Task SaveRecipe_EmptyLinesRemovesRecipe()
    {
        await using var fixture = new Fixture();
        var saved = await fixture.Recipes.SaveRecipeAsync(fixture.MenuItemId, new SaveRecipeRequest
        {
            Lines = new List<RecipeLineInput>()
        });

        Assert.False(saved.HasRecipe);
        Assert.Empty(saved.Lines);
        Assert.Empty(await fixture.Db.MenuItemRecipeLines.AsNoTracking()
            .Where(l => l.MenuItemId == fixture.MenuItemId).ToListAsync());
    }

    [Fact]
    public async Task SaveRecipe_KeepsUntouchedLineRowsInsteadOfRecreatingThem()
    {
        await using var fixture = new Fixture();
        var originalLineId = (await fixture.Db.MenuItemRecipeLines.AsNoTracking()
            .SingleAsync(l => l.MenuItemId == fixture.MenuItemId && l.InventoryItemId == fixture.RiceId)).Id;

        await fixture.Recipes.SaveRecipeAsync(fixture.MenuItemId, new SaveRecipeRequest
        {
            Lines = new List<RecipeLineInput>
            {
                new() { InventoryItemId = fixture.RiceId, QuantityInBase = 0.5m },
                new() { InventoryItemId = fixture.SaltId, QuantityInBase = 0.02m }
            }
        });

        fixture.Db.ChangeTracker.Clear();
        var rows = await fixture.Db.MenuItemRecipeLines.AsNoTracking()
            .Where(l => l.MenuItemId == fixture.MenuItemId).ToListAsync();

        var rice = Assert.Single(rows, l => l.InventoryItemId == fixture.RiceId);
        Assert.Equal(originalLineId, rice.Id);
        Assert.Equal(0.5m, rice.QuantityInBase);
        Assert.Contains(rows, l => l.InventoryItemId == fixture.SaltId);
    }

    [Fact]
    public async Task GetRecipes_ListsAllMenuItemsWithRecipeStatusAndCost()
    {
        await using var fixture = new Fixture();
        var all = await fixture.Recipes.GetRecipesAsync(new RecipesQuery());
        var linkedOnly = await fixture.Recipes.GetRecipesAsync(new RecipesQuery { LinkedOnly = true });

        var dish = Assert.Single(all);
        Assert.True(dish.HasRecipe);
        Assert.Equal(5m, dish.EstimatedCost);
        Assert.Equal("Food", dish.CategoryName);
        Assert.Single(linkedOnly);
    }

    [Fact]
    public async Task GetRecipes_HidesProfitAndMarginWithoutMarginPermission()
    {
        await using var fixture = new Fixture(canViewMargin: false);
        var dish = Assert.Single(await fixture.Recipes.GetRecipesAsync(new RecipesQuery()));

        Assert.True(dish.HasRecipe);
        Assert.Equal(5m, dish.EstimatedCost);
        Assert.Null(dish.ProfitPerItem);
        Assert.Null(dish.MarginPercent);

        var saved = await fixture.Recipes.SaveRecipeAsync(fixture.MenuItemId, new SaveRecipeRequest
        {
            Lines = new List<RecipeLineInput>
            {
                new() { InventoryItemId = fixture.RiceId, QuantityInBase = 0.25m }
            }
        });
        Assert.Null(saved.ProfitPerItem);
        Assert.Null(saved.MarginPercent);
    }

    [Fact]
    public async Task GetRecipes_ComputesProfitAndMarginFromIngredientCost()
    {
        await using var fixture = new Fixture();
        var dish = Assert.Single(await fixture.Recipes.GetRecipesAsync(new RecipesQuery()));

        Assert.Equal(80m, dish.MenuItemPrice);
        Assert.Equal(5m, dish.EstimatedCost);
        Assert.Equal(75m, dish.ProfitPerItem);
        Assert.Equal(93.8m, dish.MarginPercent);

        fixture.Db.MenuItems.Single(m => m.Id == fixture.MenuItemId).UnitPrice = 0m;
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();

        var freeDish = Assert.Single(await fixture.Recipes.GetRecipesAsync(new RecipesQuery()));
        Assert.Equal(0m, freeDish.MarginPercent);
    }

    [Fact]
    public async Task GetRecipes_WithoutRecipeReportsNoProfitOrMargin()
    {
        await using var fixture = new Fixture();
        fixture.Db.MenuItemRecipeLines.RemoveRange(fixture.Db.MenuItemRecipeLines);
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();

        var dish = Assert.Single(await fixture.Recipes.GetRecipesAsync(new RecipesQuery()));
        Assert.False(dish.HasRecipe);
        Assert.Null(dish.ProfitPerItem);
        Assert.Null(dish.MarginPercent);
    }

    [Fact]
    public async Task GetRecipes_FallsBackToMainStoreCostWhenKitchenHasNoBalance()
    {
        await using var fixture = new Fixture();
        fixture.Db.InventoryBalances.RemoveRange(
            fixture.Db.InventoryBalances.Where(b => b.ItemId == fixture.RiceId));
        fixture.Db.InventoryBalances.Add(new InventoryBalance
        {
            Id = Guid.NewGuid(), ItemId = fixture.RiceId, LocationId = fixture.MainId,
            Quantity = 5m, AverageCost = 30m, UpdatedAt = DateTime.UtcNow
        });
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();

        var dish = Assert.Single(await fixture.Recipes.GetRecipesAsync(new RecipesQuery()));
        var line = Assert.Single(dish.Lines);
        Assert.Equal(30m, line.UnitCost);
        Assert.Equal(7.5m, dish.EstimatedCost);
        Assert.Equal(72.5m, dish.ProfitPerItem);
    }

    [Fact]
    public async Task GetRecipes_FallsBackToLatestPurchaseCostWhenItemHasNoBalance()
    {
        await using var fixture = new Fixture();
        fixture.Db.InventoryBalances.RemoveRange(
            fixture.Db.InventoryBalances.Where(b => b.ItemId == fixture.RiceId));
        var receipt = new PurchaseReceipt
        {
            Id = Guid.NewGuid(), Reference = "P-TEST-1", BranchId = fixture.BranchId,
            LocationId = fixture.MainId, ReceivedAt = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            TotalCost = 40m
        };
        fixture.Db.PurchaseReceipts.Add(receipt);
        fixture.Db.PurchaseReceiptLines.Add(new PurchaseReceiptLine
        {
            Id = Guid.NewGuid(), PurchaseReceiptId = receipt.Id, Receipt = receipt, BranchId = fixture.BranchId,
            ItemId = fixture.RiceId, UnitId = fixture.KilogramId, Quantity = 2m, FactorToBase = 1m,
            QuantityInBase = 2m, UnitCost = 40m, CostPerBaseUnit = 40m, LineTotal = 80m
        });
        await fixture.Db.SaveChangesAsync();
        fixture.Db.ChangeTracker.Clear();

        var dish = Assert.Single(await fixture.Recipes.GetRecipesAsync(new RecipesQuery()));
        var line = Assert.Single(dish.Lines);
        Assert.Equal(40m, line.UnitCost);
        Assert.Equal(10m, dish.EstimatedCost);
        Assert.Equal(70m, dish.ProfitPerItem);
        Assert.Equal(87.5m, dish.MarginPercent);
    }
}

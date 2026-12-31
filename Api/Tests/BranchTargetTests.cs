using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Billing;
using RestaurantManagement.Implementation.Dtos.Configuration;
using RestaurantManagement.Implementation.Dtos.Finance;
using RestaurantManagement.Implementation.Dtos.Shifts;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Configuration;
using RestaurantManagement.Implementation.Services.Finance;
using RestaurantManagement.Implementation.Services.Shifts;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Finance;
using RestaurantManagement.Infrustructure.Models.Identity;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

/// <summary>Configuration saved in one branch and applied to selected or all other branches.</summary>
public sealed class BranchTargetTests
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

    private sealed class Fixture : IDisposable
    {
        public Guid Main { get; } = Guid.NewGuid();
        public Guid Second { get; } = Guid.NewGuid();
        public Guid Third { get; } = Guid.NewGuid();
        public Guid Closed { get; } = Guid.NewGuid();
        public Guid Foreign { get; } = Guid.NewGuid();
        public Guid Category { get; } = Guid.NewGuid();
        public Actor Actor { get; } = new();
        public RestaurantDbContext Db { get; }
        public SettingsService Settings { get; }
        public FinanceService Finance { get; }
        public ShiftService Shifts { get; }
        public BillingService Billing { get; }

        public Fixture()
        {
            var restaurant = Guid.NewGuid();
            var foreign = Guid.NewGuid();
            var tenant = new TenantContext();
            tenant.Set(restaurant, Main, isSuperAdmin: false);
            Db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
                .UseInMemoryDatabase("BranchTargets_" + Guid.NewGuid().ToString("N")).Options, tenant);
            Settings = new SettingsService(Db, Actor, tenant);
            Finance = new FinanceService(Db, Actor, null!);
            Shifts = new ShiftService(Db, Actor);
            Billing = new BillingService(Db, Actor, null!);

            Db.Restaurants.AddRange(
                new Restaurant { Id = restaurant, Name = "Test", Slug = "test", FinanceAllowed = true, InventoryAllowed = true },
                new Restaurant { Id = foreign, Name = "Foreign", Slug = "foreign" });
            Db.Branches.AddRange(
                new Branch { Id = Main, RestaurantId = restaurant, Name = "Main", Code = "MAIN" },
                new Branch { Id = Second, RestaurantId = restaurant, Name = "Second", Code = "SEC" },
                new Branch { Id = Third, RestaurantId = restaurant, Name = "Third", Code = "THI" },
                new Branch { Id = Closed, RestaurantId = restaurant, Name = "Closed", Code = "CLO", IsActive = false },
                new Branch { Id = Foreign, RestaurantId = foreign, Name = "Foreign", Code = "FOR" });
            // Third has no settings row yet, like a branch nobody has configured.
            Db.RestaurantSettings.AddRange(
                new RestaurantSettings { Id = Guid.NewGuid(), BranchId = Main, RestaurantName = "Test", BranchName = "Main", TaxRate = 5m },
                new RestaurantSettings { Id = Guid.NewGuid(), BranchId = Second, RestaurantName = "Test", BranchName = "Second", TaxRate = 5m, Phone = "0911", Address = "Bole", TelebirrNumber = "0922" },
                new RestaurantSettings { Id = Guid.NewGuid(), BranchId = Closed, RestaurantName = "Test", BranchName = "Closed", TaxRate = 5m },
                new RestaurantSettings { Id = Guid.NewGuid(), BranchId = Foreign, RestaurantName = "Foreign", BranchName = "Foreign", TaxRate = 5m });
            Db.FinanceCategories.Add(new FinanceCategory
            {
                Id = Category, RestaurantId = restaurant, Name = "Rent", Type = FinanceEntryType.Expense,
                Group = FinanceCategoryGroup.Operating, IsActive = true
            });
            Db.SaveChanges();
        }

        public RestaurantSettings? SettingsOf(Guid branch) =>
            Db.RestaurantSettings.IgnoreQueryFilters().AsNoTracking().SingleOrDefault(s => s.BranchId == branch);

        public UpdateRestaurantSettingsRequest Request() => new()
        {
            Restaurant = "Test", Branch = "Main", Phone = "0900", Address = "Piassa", TaxRate = 15m,
            TipPresets = [5m, 10m], Cash = true, Telebirr = "0999"
        };

        public void Dispose() => Db.Dispose();
    }

    [Fact]
    public async Task WithoutTargets_OnlyTheCurrentBranchChanges()
    {
        using var f = new Fixture();
        await f.Settings.UpdateAsync(f.Request());
        await f.Finance.UpdateSettingsAsync(new UpdateFinanceSettingsRequest { StockCostMethod = "USAGE" });

        Assert.Equal(15m, f.SettingsOf(f.Main)!.TaxRate);
        Assert.Equal(5m, f.SettingsOf(f.Second)!.TaxRate);
        Assert.Equal(StockCostMethod.Usage, f.SettingsOf(f.Main)!.FinanceStockCostMethod);
        Assert.Equal(StockCostMethod.Purchases, f.SettingsOf(f.Second)!.FinanceStockCostMethod);
        Assert.Null(f.SettingsOf(f.Third));
    }

    [Fact]
    public async Task AllBranches_CopiesRulesButKeepsEachBranchsOwnContactDetails()
    {
        using var f = new Fixture();
        var request = f.Request();
        request.AllBranches = true;
        await f.Settings.UpdateAsync(request);

        foreach (var branch in new[] { f.Main, f.Second, f.Third })
        {
            Assert.Equal(15m, f.SettingsOf(branch)!.TaxRate);
            Assert.Equal("0999", f.SettingsOf(branch)!.TelebirrNumber);
        }
        var second = f.SettingsOf(f.Second)!;
        Assert.Equal(("Second", "0911", "Bole"), (second.BranchName, second.Phone, second.Address));
        Assert.Equal("Third", f.SettingsOf(f.Third)!.BranchName);
        Assert.Equal(5m, f.SettingsOf(f.Closed)!.TaxRate);
        Assert.Equal(5m, f.SettingsOf(f.Foreign)!.TaxRate);

        // The payout account change is recorded in every branch it touched, with that branch's old value.
        var audits = await f.Db.InventorySettingAudits.IgnoreQueryFilters()
            .Where(a => a.SettingKey == "payments.telebirr").ToListAsync();
        Assert.Equal(3, audits.Count);
        Assert.Equal("0922", audits.Single(a => a.BranchId == f.Second).OldValue);
    }

    [Fact]
    public async Task Sections_CanBeLeftOut()
    {
        using var f = new Fixture();
        var request = f.Request();
        request.BranchIds = [f.Second];
        request.ApplyPayments = false;
        await f.Settings.UpdateAsync(request);

        Assert.Equal(15m, f.SettingsOf(f.Second)!.TaxRate);
        Assert.Equal("0922", f.SettingsOf(f.Second)!.TelebirrNumber);
        Assert.Equal("0999", f.SettingsOf(f.Main)!.TelebirrNumber);
        Assert.Null(f.SettingsOf(f.Third));
    }

    [Fact]
    public async Task SelectedBranches_GetFinanceAndInventoryRules()
    {
        using var f = new Fixture();
        await f.Finance.UpdateSettingsAsync(new UpdateFinanceSettingsRequest
        {
            StockCostMethod = "USAGE", DeductSalesTax = false, BranchIds = [f.Third]
        });
        await f.Settings.UpdateInventorySettingsAsync(new UpdateInventorySettingsRequest
        {
            BlockNegativeStock = true, ApprovalThreshold = 250m, BranchIds = [f.Third]
        });

        var third = f.SettingsOf(f.Third)!;
        Assert.Equal(StockCostMethod.Usage, third.FinanceStockCostMethod);
        Assert.False(third.FinanceDeductSalesTax);
        Assert.True(third.InventoryBlockNegativeStock);
        Assert.Equal(250m, third.InventoryAdjustmentApprovalThreshold);
        Assert.False(f.SettingsOf(f.Second)!.InventoryBlockNegativeStock);
        Assert.Equal(2, await f.Db.InventorySettingAudits.IgnoreQueryFilters().CountAsync(a => a.BranchId == f.Third));
    }

    [Fact]
    public async Task OtherRestaurantsAndClosedBranches_AreRefused()
    {
        using var f = new Fixture();
        foreach (var branch in new[] { f.Foreign, f.Closed, Guid.NewGuid() })
        {
            await Assert.ThrowsAsync<ValidationException>(() => f.Finance.UpdateSettingsAsync(
                new UpdateFinanceSettingsRequest { StockCostMethod = "USAGE", BranchIds = [f.Second, branch] }));
        }
        Assert.Equal(StockCostMethod.Purchases, f.SettingsOf(f.Main)!.FinanceStockCostMethod);
        Assert.Equal(StockCostMethod.Purchases, f.SettingsOf(f.Second)!.FinanceStockCostMethod);
    }

    [Fact]
    public async Task WithoutBranchTargetPermission_OtherBranchesAreRefused()
    {
        using var f = new Fixture();
        f.Actor.Role = Roles.Manager;
        f.Actor.Denied.Add(Permissions.TablesManage);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Billing.CreateTableAsync(
            new CreateTableRequest { Number = "1", Capacity = 4, AllBranches = true }));
        f.Db.ChangeTracker.Clear(); // Each request has its own context.
        await f.Billing.CreateTableAsync(new CreateTableRequest { Number = "1", Capacity = 4, BranchIds = [f.Main] });
        Assert.Equal(1, await f.Db.RestaurantTables.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task GrantedPermission_ChangesOtherBranchesToo()
    {
        using var f = new Fixture();
        f.Actor.Role = Roles.Manager;
        await f.Billing.CreateTableAsync(new CreateTableRequest { Number = "1", Capacity = 4, BranchIds = [f.Second] });
        var tables = await f.Db.RestaurantTables.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(2, tables.Count);
        Assert.Contains(tables, t => t.BranchId == f.Second);
    }

    [Fact]
    public async Task Tables_AreAddedThenUpdatedByNumber()
    {
        using var f = new Fixture();
        var table = await f.Billing.CreateTableAsync(new CreateTableRequest { Number = "1", Capacity = 4, AllBranches = true });
        await f.Billing.UpdateTableAsync(table.Id, new UpdateTableRequest { Number = "T1", Capacity = 6, BranchIds = [f.Second] });

        var tables = await f.Db.RestaurantTables.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(3, tables.Count);
        Assert.Equal(("T1", 6), Of(f.Main));
        Assert.Equal(("T1", 6), Of(f.Second));
        Assert.Equal(("1", 4), Of(f.Third));

        (string, int) Of(Guid branch) => tables.Where(t => t.BranchId == branch).Select(t => (t.Number, t.Capacity)).Single();
    }

    [Fact]
    public async Task Shifts_FollowARenameAndProtectAssignedStaff()
    {
        using var f = new Fixture();
        var shift = await f.Shifts.CreateShiftAsync(new CreateShiftRequest { Name = "Night", StartMinutes = 1200, EndMinutes = 120, AllBranches = true });
        await f.Shifts.UpdateShiftAsync(shift.Id, new UpdateShiftRequest { Name = "Late", StartMinutes = 1260, EndMinutes = 120, IsActive = true, AllBranches = true });

        var shifts = await f.Db.Shifts.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(3, shifts.Count);
        Assert.All(shifts, s => Assert.Equal(("Late", 1260), (s.Name, s.StartMinutes)));

        var cook = new User { Id = Guid.NewGuid(), FullName = "Cook", Username = "cook", IsActive = true };
        f.Db.Users.Add(cook);
        f.Db.UserShifts.Add(new UserShift { UserId = cook.Id, ShiftId = shifts.Single(s => s.BranchId == f.Second).Id });
        await f.Db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<ValidationException>(() => f.Shifts.UpdateShiftAsync(shift.Id,
            new UpdateShiftRequest { Name = "Late", StartMinutes = 1260, EndMinutes = 120, IsActive = false, AllBranches = true }));
        Assert.Contains("Second", error.Errors["Shift"][0]);
        Assert.True(await f.Db.Shifts.IgnoreQueryFilters().AsNoTracking().AllAsync(s => s.IsActive));
    }

    [Fact]
    public async Task RecurringBills_KeepEachBranchsOwnDueDate()
    {
        using var f = new Fixture();
        SaveRecurringExpenseRequest Bill(decimal amount, DateOnly due) => new()
        {
            Name = "Rent", CategoryId = f.Category, Amount = amount, Frequency = "MONTHLY", NextDueDate = due, IsActive = true, AllBranches = true
        };
        var rent = await f.Finance.CreateRecurringAsync(Bill(100m, new(2026, 1, 31)));
        var second = await f.Db.RecurringExpenses.IgnoreQueryFilters().SingleAsync(r => r.BranchId == f.Second);
        Assert.Equal(new DateOnly(2026, 1, 31), second.NextDueDate);
        second.NextDueDate = new(2026, 3, 31);
        await f.Db.SaveChangesAsync();

        await f.Finance.UpdateRecurringAsync(rent.Id, Bill(120m, new(2026, 2, 28)));

        var bills = await f.Db.RecurringExpenses.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        Assert.Equal(3, bills.Count);
        Assert.All(bills, b => Assert.Equal(120m, b.Amount));
        Assert.Equal(new DateOnly(2026, 2, 28), bills.Single(b => b.BranchId == f.Main).NextDueDate);
        Assert.Equal(new DateOnly(2026, 3, 31), bills.Single(b => b.BranchId == f.Second).NextDueDate);
    }
}

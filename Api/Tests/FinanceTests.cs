using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Finance;
using RestaurantManagement.Implementation.Dtos.Tenancy;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Implementation.Services.Finance;
using RestaurantManagement.Implementation.Services.Tenancy;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Billing;
using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Enums.Inventory;
using RestaurantManagement.Infrustructure.Models.Billing;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Finance;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Models.Orders;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class FinanceTests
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

    private sealed class Numbers : IFinanceNumberService
    {
        private int _next;
        public Task<string> NextExpenseNumberAsync(CancellationToken ct = default) => Task.FromResult($"E-{++_next:000}");
        public Task<string> NextIncomeNumberAsync(CancellationToken ct = default) => Task.FromResult($"I-{++_next:000}");
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _name = "Finance_" + Guid.NewGuid().ToString("N");
        public Guid RestaurantId { get; } = Guid.NewGuid();
        public Guid BranchId { get; } = Guid.NewGuid();
        public Guid OtherBranchId { get; } = Guid.NewGuid();
        public Guid ForeignBranchId { get; } = Guid.NewGuid();
        public Actor Actor { get; } = new();
        public TenantContext Tenant { get; } = new();
        public RestaurantDbContext Db { get; }
        public FinanceService Finance { get; }
        public FinancePayrollService Payroll { get; }
        public FinanceReportService Reports { get; }

        public Fixture()
        {
            Tenant.Set(RestaurantId, BranchId, isSuperAdmin: false);
            Db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
                .UseInMemoryDatabase(_name).Options, Tenant);
            var numbers = new Numbers();
            Finance = new FinanceService(Db, Actor, numbers);
            Payroll = new FinancePayrollService(Db, Actor, numbers, Tenant);
            Reports = new FinanceReportService(Db, Actor, Tenant);

            var foreign = Guid.NewGuid();
            Db.Restaurants.AddRange(
                new Restaurant { Id = RestaurantId, Name = "Test", Slug = "test", FinanceAllowed = true },
                new Restaurant { Id = foreign, Name = "Foreign", Slug = "foreign" });
            Db.Branches.AddRange(
                new Branch { Id = BranchId, RestaurantId = RestaurantId, Name = "Main", Code = "MAIN" },
                new Branch { Id = OtherBranchId, RestaurantId = RestaurantId, Name = "Second", Code = "SEC" },
                new Branch { Id = ForeignBranchId, RestaurantId = foreign, Name = "Foreign", Code = "FOR" });
            Db.FinanceCategories.AddRange(
                NewCategory("Packaging", FinanceEntryType.Expense, FinanceCategoryGroup.CostOfGoods),
                NewCategory("Salaries & wages", FinanceEntryType.Expense, FinanceCategoryGroup.Payroll),
                NewCategory("Rent", FinanceEntryType.Expense, FinanceCategoryGroup.Operating),
                NewCategory("Electricity", FinanceEntryType.Expense, FinanceCategoryGroup.Operating),
                NewCategory("Water", FinanceEntryType.Expense, FinanceCategoryGroup.Operating),
                NewCategory("Bank charges & loan interest", FinanceEntryType.Expense, FinanceCategoryGroup.TaxAndFinance),
                NewCategory("Owner withdrawals", FinanceEntryType.Expense, FinanceCategoryGroup.CashOnly),
                NewCategory("Events & catering", FinanceEntryType.Income, FinanceCategoryGroup.OtherIncome));
            Db.RestaurantSettings.Add(new RestaurantSettings { Id = Guid.NewGuid(), BranchId = BranchId });
            Db.SaveChanges();
        }

        private FinanceCategory NewCategory(string name, FinanceEntryType type, FinanceCategoryGroup group) => new()
        {
            Id = Guid.NewGuid(), RestaurantId = RestaurantId, Name = name, Type = type, Group = group, IsActive = true
        };

        public Guid Category(string name) => Db.FinanceCategories.Single(c => c.Name == name).Id;

        public Task<FinanceEntryDto> Record(string category, decimal amount, DateOnly day, bool paid = true) =>
            Finance.CreateEntryAsync(new SaveFinanceEntryRequest
            {
                CategoryId = Category(category), Amount = amount, EntryDate = day, IsPaid = paid
            });

        /// <summary>A settled bill of <paramref name="net"/> plus 15% tax, with an optional tip.</summary>
        public Payment Sell(decimal net, DateOnly day, decimal tip = 0m, Guid? branch = null)
        {
            var tax = net * 0.15m;
            var at = RestaurantClock.StartOfDayUtc(day).AddHours(12);
            var order = new Order
            {
                Id = Guid.NewGuid(), OrderNumber = "O", TableNumber = "1", WaiterId = Guid.NewGuid(), BranchId = branch ?? BranchId,
                Subtotal = net, TaxTotal = tax, GrandTotal = net + tax, CreatedAt = at
            };
            var payment = new Payment
            {
                Id = Guid.NewGuid(), Order = order, OrderId = order.Id, InitiatedById = Guid.NewGuid(), BranchId = branch ?? BranchId,
                Method = PaymentMethod.Cash, BaseAmount = net + tax, TipAmount = tip, TotalAmount = net + tax + tip,
                Status = PaymentGatewayStatus.Paid, CreatedAt = at, SettledAt = at
            };
            Db.Payments.Add(payment);
            return payment;
        }

        public void Purchase(decimal cost, DateOnly day, Guid? branch = null) => Db.PurchaseReceipts.Add(new PurchaseReceipt
        {
            Id = Guid.NewGuid(), Reference = "P", LocationId = Guid.NewGuid(), TotalCost = cost, BranchId = branch ?? BranchId,
            ReceivedAt = RestaurantClock.StartOfDayUtc(day).AddHours(9)
        });

        public void Move(StockTransactionType type, decimal quantity, decimal unitCost, DateOnly day) =>
            Db.StockTransactions.Add(new StockTransaction
            {
                Id = Guid.NewGuid(), ItemId = Guid.NewGuid(), LocationId = Guid.NewGuid(), BranchId = BranchId,
                Type = type, QuantityDelta = quantity, UnitCost = unitCost,
                CreatedAt = RestaurantClock.StartOfDayUtc(day).AddHours(13)
            });

        public void Dispose() => Db.Dispose();
    }

    private static readonly DateOnly First = new(2026, 11, 1);
    private static readonly DateOnly Last = new(2026, 11, 30);
    private static readonly DateOnly Mid = new(2026, 11, 15);
    private static readonly FinanceReportQuery November = new() { From = First, To = Last };

    [Fact]
    public async Task Report_AddsUpFromSalesToNetProfit()
    {
        using var f = new Fixture();
        f.Sell(10_000m, Mid, tip: 500m);
        f.Purchase(3_000m, Mid);
        await f.Db.SaveChangesAsync();
        await f.Record("Packaging", 200m, Mid);
        await f.Record("Salaries & wages", 2_000m, Last);
        await f.Record("Rent", 1_500m, First);
        await f.Record("Electricity", 300m, Mid);
        await f.Record("Bank charges & loan interest", 100m, Mid);
        await f.Record("Events & catering", 800m, Mid);
        await f.Record("Owner withdrawals", 5_000m, Mid);

        var report = await f.Reports.GetReportAsync(November);
        var s = report.Statement;

        Assert.Equal(11_500m, s.GrossSales);
        Assert.Equal(1_500m, s.SalesTax);
        Assert.Equal(10_000m, s.NetSales);
        Assert.Equal(3_200m, s.CostOfGoods);
        Assert.Equal(6_800m, s.GrossProfit);
        Assert.Equal(6_800m + 800m - 2_000m - 1_800m, s.OperatingProfit);
        Assert.Equal(3_700m, s.NetProfit);
        // Tips and owner withdrawals never touch profit.
        Assert.Equal(s.NetProfit, s.TotalIncome - s.TotalExpenses);
        Assert.Equal(s.TotalExpenses, report.Expenses.Sum(e => e.Amount));
        Assert.Equal(s.NetProfit, report.Points.Sum(p => p.Profit));
        Assert.Equal(68m, report.Ratios.GrossMargin);
        Assert.Equal(52m, report.Ratios.PrimeCost);
        // (2000 + 1800 + 100 - 800) / 0.68
        Assert.Equal(4_558.82m, report.Ratios.BreakEvenSales);

        Assert.Equal(11_500m + 500m + 800m, report.CashFlow.In);
        Assert.Equal(3_000m + 200m + 2_000m + 1_500m + 300m + 100m + 5_000m, report.CashFlow.Out);
        Assert.DoesNotContain(report.Expenses, e => e.Name == "Owner withdrawals");
    }

    [Fact]
    public async Task Report_TakesRefundsOffOnTheDayTheyHappen()
    {
        using var f = new Fixture();
        var payment = f.Sell(1_000m, new DateOnly(2026, 10, 31));
        payment.Status = PaymentGatewayStatus.Refunded;
        payment.UpdatedAt = RestaurantClock.StartOfDayUtc(First).AddHours(10);
        await f.Db.SaveChangesAsync();

        var october = (await f.Reports.GetReportAsync(new FinanceReportQuery { From = new(2026, 10, 1), To = new(2026, 10, 31) })).Statement;
        var november = (await f.Reports.GetReportAsync(November)).Statement;

        Assert.Equal(1_000m, october.NetSales);
        Assert.Equal(0m, november.GrossSales);
        Assert.Equal(1_150m, november.Refunds);
        Assert.Equal(-1_000m, november.NetSales);
    }

    [Fact]
    public async Task Report_UsesBillTaxShareWhenTheBillWasDiscounted()
    {
        using var f = new Fixture();
        var payment = f.Sell(1_000m, Mid);
        var bill = new Bill
        {
            Id = Guid.NewGuid(), BillNumber = "B", BranchId = f.BranchId, DiningSessionId = Guid.NewGuid(), RequestedById = Guid.NewGuid(),
            Subtotal = 1_000m, TaxTotal = 150m, DiscountAmount = 115m
        };
        f.Db.Bills.Add(bill);
        payment.BillId = bill.Id;
        payment.BaseAmount = payment.TotalAmount = 1_035m;
        await f.Db.SaveChangesAsync();

        var s = (await f.Reports.GetReportAsync(November)).Statement;

        Assert.Equal(135m, s.SalesTax);
        Assert.Equal(900m, s.NetSales);
    }

    [Fact]
    public async Task Report_StockRuleSwitchesBetweenPurchasesAndUsage()
    {
        using var f = new Fixture();
        f.Sell(1_000m, Mid);
        f.Purchase(900m, Mid);
        f.Move(StockTransactionType.Purchase, 90m, 10m, Mid);
        f.Move(StockTransactionType.TransferOut, -50m, 10m, Mid);
        f.Move(StockTransactionType.Consumption, -20m, 10m, Mid);
        f.Move(StockTransactionType.Waste, -5m, 10m, Mid);
        f.Move(StockTransactionType.CountCorrection, 1m, 10m, Mid);
        await f.Db.SaveChangesAsync();

        Assert.Equal(900m, (await f.Reports.GetReportAsync(November)).Statement.StockCost);

        await f.Finance.UpdateSettingsAsync(new UpdateFinanceSettingsRequest { StockCostMethod = "USAGE", DeductSalesTax = false });
        var report = await f.Reports.GetReportAsync(November);

        Assert.Equal(240m, report.Statement.StockCost);
        Assert.Equal(900m, report.StockPurchased);
        Assert.Equal("USAGE", report.StockCostMethod);
        // Tax now stays inside sales.
        Assert.Equal(1_150m, report.Statement.NetSales);
        // Cash still left the till for the whole delivery.
        Assert.Equal(900m, report.CashFlow.Out);
    }

    [Fact]
    public async Task Report_UsesLocalDaysAtMonthEdges()
    {
        using var f = new Fixture();
        // 1 Nov 00:30 in Addis Ababa is still 31 Oct in UTC.
        f.Sell(100m, First).SettledAt = new DateTime(2026, 10, 31, 21, 30, 0, DateTimeKind.Utc);
        f.Sell(100m, Last).SettledAt = new DateTime(2026, 11, 30, 21, 30, 0, DateTimeKind.Utc);
        await f.Db.SaveChangesAsync();

        var report = await f.Reports.GetReportAsync(November);

        Assert.Equal(100m, report.Statement.NetSales);
        Assert.Equal(100m, report.Points[0].Income);
    }

    [Fact]
    public async Task UnpaidExpense_CountsInProfitButNotInCash()
    {
        using var f = new Fixture();
        var entry = await f.Finance.CreateEntryAsync(new SaveFinanceEntryRequest
        {
            CategoryId = f.Category("Rent"), Amount = 700m, EntryDate = Mid, IsPaid = false, DueDate = Mid
        });
        Assert.Equal("OVERDUE", entry.Status);

        var before = await f.Reports.GetReportAsync(November);
        Assert.Equal(-700m, before.Statement.NetProfit);
        Assert.Equal(0m, before.CashFlow.Out);
        Assert.Equal(700m, before.Position.OverdueExpenses);

        await f.Finance.SettleEntryAsync(entry.Id, new SettleFinanceEntryRequest { PaidOn = new(2026, 12, 2), PaymentMethod = "BANK" });

        Assert.Equal(0m, (await f.Reports.GetReportAsync(November)).CashFlow.Out);
        var december = await f.Reports.GetReportAsync(new FinanceReportQuery { From = new(2026, 12, 1), To = new(2026, 12, 31) });
        Assert.Equal(700m, december.CashFlow.Out);
        Assert.Equal(0m, december.Statement.NetProfit);
        Assert.Equal(0m, december.Position.UnpaidExpenses);
    }

    [Fact]
    public async Task VoidedEntry_LeavesTheReportAndCannotChangeAgain()
    {
        using var f = new Fixture();
        var entry = await f.Record("Rent", 700m, Mid);
        await Assert.ThrowsAsync<ValidationException>(() => f.Finance.VoidEntryAsync(entry.Id, new VoidFinanceEntryRequest()));
        await f.Finance.VoidEntryAsync(entry.Id, new VoidFinanceEntryRequest { Reason = "Entered twice" });

        Assert.Equal(0m, (await f.Reports.GetReportAsync(November)).Statement.TotalExpenses);
        Assert.Empty((await f.Finance.GetEntriesAsync(new FinanceEntriesQuery())).Data!);
        Assert.Single((await f.Finance.GetEntriesAsync(new FinanceEntriesQuery { Status = "VOIDED" })).Data!);
        await Assert.ThrowsAsync<ConflictException>(() => f.Finance.VoidEntryAsync(entry.Id, new VoidFinanceEntryRequest { Reason = "x" }));
    }

    [Fact]
    public async Task Report_CombinesAllBranchesWithPermission()
    {
        using var f = new Fixture();
        f.Sell(100m, Mid);
        f.Sell(200m, Mid, branch: f.OtherBranchId);
        f.Sell(9_999m, Mid, branch: f.ForeignBranchId);
        await f.Db.SaveChangesAsync();
        var all = new FinanceReportQuery { From = First, To = Last, AllBranches = true };

        Assert.Equal(100m, (await f.Reports.GetReportAsync(November)).Statement.NetSales);
        Assert.Equal(300m, (await f.Reports.GetReportAsync(all)).Statement.NetSales);

        f.Actor.Role = Roles.Manager;
        f.Actor.Denied.Add(Permissions.FinanceReports);
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Reports.GetReportAsync(all));
        f.Actor.Denied.Remove(Permissions.FinanceReports);
        Assert.Equal(300m, (await f.Reports.GetReportAsync(all)).Statement.NetSales);
    }

    [Fact]
    public async Task SalariesAreHiddenWithoutPayrollPermission()
    {
        using var f = new Fixture();
        var salary = await f.Record("Salaries & wages", 5_000m, Mid);
        await f.Record("Water", 50m, Mid);
        f.Actor.Denied.Add(Permissions.FinancePayroll);

        Assert.Equal("Water", Assert.Single((await f.Finance.GetEntriesAsync(new FinanceEntriesQuery { Status = "ALL" })).Data!).CategoryName);
        Assert.Equal(50m, (await f.Finance.GetEntryTotalsAsync(new FinanceEntriesQuery())).Expenses);
        Assert.DoesNotContain(await f.Finance.GetCategoriesAsync(true), c => c.Group == "PAYROLL");
        await Assert.ThrowsAsync<NotFoundException>(() => f.Finance.VoidEntryAsync(salary.Id, new VoidFinanceEntryRequest { Reason = "x" }));
        await Assert.ThrowsAsync<ForbiddenException>(() => f.Record("Salaries & wages", 1m, Mid));
    }

    [Fact]
    public async Task Payroll_PaysEachPersonOncePerMonth()
    {
        using var f = new Fixture();
        var cook = await f.Payroll.CreateEmployeeAsync(new SaveFinanceEmployeeRequest { FullName = "Cook", MonthlySalary = 8_000m });
        await f.Payroll.CreateEmployeeAsync(new SaveFinanceEmployeeRequest { FullName = "Guard", MonthlySalary = 4_000m });

        var run = new RunPayrollRequest
        {
            Period = Mid,
            Lines = { new PayrollLineInput { EmployeeId = cook.Id, Bonus = 500m, Deduction = 200m } }
        };
        var month = await f.Payroll.RunPayrollAsync(run);

        Assert.Equal(12_300m, month.Total);
        Assert.Equal(8_300m, month.Paid);
        Assert.Equal(4_000m, month.Remaining);
        await Assert.ThrowsAsync<ConflictException>(() => f.Payroll.RunPayrollAsync(run));

        var report = await f.Reports.GetReportAsync(November);
        Assert.Equal(8_300m, report.Statement.Payroll);

        // Voiding frees the month so a wrong salary can be paid again.
        var entryId = month.Lines.Single(l => l.EmployeeId == cook.Id).EntryId!.Value;
        await f.Finance.VoidEntryAsync(entryId, new VoidFinanceEntryRequest { Reason = "Wrong bonus" });
        await f.Payroll.RunPayrollAsync(run);
    }

    [Fact]
    public async Task RecurringBill_RecordsOnceAndKeepsItsDayOfMonth()
    {
        using var f = new Fixture();
        var rent = await f.Finance.CreateRecurringAsync(new SaveRecurringExpenseRequest
        {
            Name = "Shop rent", CategoryId = f.Category("Rent"), Amount = 20_000m, Frequency = "MONTHLY",
            NextDueDate = new(2026, 1, 31)
        });
        Assert.True(rent.IsDue);

        var request = new RecordRecurringExpenseRequest { DueDate = new(2026, 1, 31), Amount = 21_000m };
        var entry = await f.Finance.RecordRecurringAsync(rent.Id, request);
        Assert.Equal(21_000m, entry.Amount);
        Assert.Equal(new DateOnly(2026, 1, 31), entry.EntryDate);
        await Assert.ThrowsAsync<ConflictException>(() => f.Finance.RecordRecurringAsync(rent.Id, request));

        var february = await f.Finance.GetRecurringAsync();
        Assert.Equal(new DateOnly(2026, 2, 28), february.Single().NextDueDate);
        var march = await f.Finance.SkipRecurringAsync(rent.Id, new SkipRecurringExpenseRequest { DueDate = new(2026, 2, 28) });
        Assert.Equal(new DateOnly(2026, 3, 31), march.NextDueDate);
    }

    [Theory]
    [InlineData("2026-11-01", "2026-11-30", "2026-10-01", "2026-10-31")]
    [InlineData("2026-12-01", "2026-12-31", "2026-11-01", "2026-11-30")]
    [InlineData("2026-11-01", "2026-11-10", "2026-10-01", "2026-10-10")]
    [InlineData("2026-01-01", "2026-12-31", "2025-01-01", "2025-12-31")]
    [InlineData("2026-11-09", "2026-11-15", "2026-11-02", "2026-11-08")]
    public void PreviousPeriod_ComparesLikeWithLike(string from, string to, string previousFrom, string previousTo)
        => Assert.Equal(
            (DateOnly.Parse(previousFrom), DateOnly.Parse(previousTo)),
            FinanceReportService.PreviousPeriod(DateOnly.Parse(from), DateOnly.Parse(to)));

    [Fact]
    public async Task UsedCategory_CannotChangeTypeOrLeavePayroll()
    {
        using var f = new Fixture();
        await f.Record("Salaries & wages", 100m, Mid);
        var id = f.Category("Salaries & wages");

        await Assert.ThrowsAsync<ConflictException>(() => f.Finance.UpdateCategoryAsync(id,
            new SaveFinanceCategoryRequest { Name = "Salaries", Type = "EXPENSE", Group = "OPERATING" }));
        var renamed = await f.Finance.UpdateCategoryAsync(id,
            new SaveFinanceCategoryRequest { Name = "Wages", Type = "EXPENSE", Group = "PAYROLL" });
        Assert.Equal("Wages", renamed.Name);
        await Assert.ThrowsAsync<ValidationException>(() => f.Finance.CreateCategoryAsync(
            new SaveFinanceCategoryRequest { Name = "Bad", Type = "INCOME", Group = "OPERATING" }));
    }

    [Fact]
    public async Task EnablingTheModule_AddsNoCategories()
    {
        await using var db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase("FinanceModule_" + Guid.NewGuid().ToString("N")).Options);
        var id = Guid.NewGuid();
        db.Restaurants.Add(new Restaurant { Id = id, Name = "Test", Slug = "test" });
        await db.SaveChangesAsync();
        var service = new PlatformService(db);

        Assert.False((await service.GetRestaurantAsync(id)).FinanceAllowed);
        await service.SetRestaurantModulesAsync(id, new UpdateRestaurantModulesRequest { InventoryAllowed = true, FinanceAllowed = true });

        // Leaving the switch out keeps it as it is.
        var kept = await service.SetRestaurantModulesAsync(id, new UpdateRestaurantModulesRequest { InventoryAllowed = true });
        Assert.True(kept.FinanceAllowed);
        Assert.Empty(await db.FinanceCategories.IgnoreQueryFilters().ToListAsync());
    }
}

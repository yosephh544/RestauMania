using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Finance;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Finance;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Billing;
using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Enums.Inventory;

namespace RestaurantManagement.Implementation.Services.Finance;

/// <summary>
/// Builds the profit statement, cash flow and current position. Each source is read from
/// the table that owns it: sales from payments, tips from the tip ledger, stock from
/// inventory, everything else from finance entries. Nothing is copied between them, so an
/// amount can only be counted once.
/// </summary>
public class FinanceReportService : IFinanceReportService
{
    private const int MaxDays = 1100;
    private const int MaxDailyPoints = 62;
    private const string ArifPay = "ARIFPAY";
    private const string Unspecified = "UNSPECIFIED";

    // Every movement that takes stock away without selling it as stock. Transfers only
    // change location and opening balances are not a cost of the period.
    private static readonly StockTransactionType[] UsageTypes =
    [
        StockTransactionType.Consumption,
        StockTransactionType.Waste,
        StockTransactionType.Adjustment,
        StockTransactionType.CountCorrection
    ];

    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ITenantContext _tenant;

    public FinanceReportService(RestaurantDbContext db, ICurrentUserService currentUser, ITenantContext tenant)
    {
        _db = db;
        _currentUser = currentUser;
        _tenant = tenant;
    }

    private sealed record BranchRules(bool UseStockUsage, bool DeductSalesTax);

    private sealed record EntryRow(
        Guid CategoryId, string CategoryName, string? CategoryNameAm,
        FinanceEntryType Type, FinanceCategoryGroup Group, DateOnly Day, decimal Amount);

    private sealed record CashRow(string Source, string Method, decimal In, decimal Out);

    /// <summary>Everything that happened between two local days.</summary>
    private sealed class PeriodData
    {
        public List<(DateOnly Day, decimal Base, decimal Tax)> Sales { get; } = new();
        public List<(DateOnly Day, decimal Base, decimal Tax)> Refunds { get; } = new();
        public List<(DateOnly Day, decimal Amount)> StockCost { get; } = new();
        public List<EntryRow> Entries { get; set; } = new();
        public List<CashRow> Cash { get; } = new();
        public decimal StockPurchased { get; set; }
        public decimal StockUsed { get; set; }
    }

    public async Task<FinanceReportDto> GetReportAsync(FinanceReportQuery query, CancellationToken ct = default)
    {
        if (query.From == default || query.To == default)
            throw new ValidationException("From", "Choose the report period.");
        if (query.From > query.To)
            throw new ValidationException("To", "The end date must be on or after the start date.");
        if (query.To.DayNumber - query.From.DayNumber >= MaxDays)
            throw new ValidationException("To", "Choose a period of three years or less.");

        var branches = await ResolveBranchesAsync(query.AllBranches, ct);
        var branchIds = branches.Keys.ToList();
        var (previousFrom, previousTo) = PreviousPeriod(query.From, query.To);

        var current = await LoadAsync(branches, branchIds, query.From, query.To, ct);
        var previous = await LoadAsync(branches, branchIds, previousFrom, previousTo, ct);
        var statement = BuildStatement(current);
        var monthly = query.To.DayNumber - query.From.DayNumber + 1 > MaxDailyPoints;
        var methods = branches.Values.Select(b => b.UseStockUsage).Distinct().ToList();

        return new FinanceReportDto
        {
            From = query.From,
            To = query.To,
            PreviousFrom = previousFrom,
            PreviousTo = previousTo,
            AllBranches = query.AllBranches,
            StockCostMethod = methods.Count > 1
                ? "MIXED"
                : (methods[0] ? StockCostMethod.Usage : StockCostMethod.Purchases).ToWire(),
            StockPurchased = Round(current.StockPurchased),
            StockUsed = Round(current.StockUsed),
            Statement = statement,
            Previous = BuildStatement(previous),
            Ratios = BuildRatios(statement, query.To.DayNumber - query.From.DayNumber + 1),
            Expenses = BuildExpenses(current, previous),
            Income = BuildCategories(current, previous, FinanceEntryType.Income),
            Monthly = monthly,
            Points = BuildPoints(current, query.From, query.To, monthly),
            CashFlow = BuildCashFlow(current.Cash),
            Position = await BuildPositionAsync(branchIds, ct)
        };
    }

    // ── Scope ────────────────────────────────────────────────────────────────

    private async Task<Dictionary<Guid, BranchRules>> ResolveBranchesAsync(bool allBranches, CancellationToken ct)
    {
        List<Guid> ids;
        if (allBranches)
        {
            if (!_currentUser.HasPermission(Permissions.FinanceReports))
                throw new ForbiddenException("You do not have permission to combine all branches.");
            ids = await _db.Branches.AsNoTracking().IgnoreQueryFilters()
                .Where(b => b.RestaurantId == _tenant.RestaurantId)
                .Select(b => b.Id)
                .ToListAsync(ct);
        }
        else
        {
            ids = [_tenant.BranchId];
        }

        var settings = await _db.RestaurantSettings.AsNoTracking().IgnoreQueryFilters()
            .Where(s => ids.Contains(s.BranchId))
            .Select(s => new { s.BranchId, s.FinanceStockCostMethod, s.FinanceDeductSalesTax })
            .ToDictionaryAsync(s => s.BranchId, ct);

        return ids.ToDictionary(id => id, id => settings.TryGetValue(id, out var s)
            ? new BranchRules(s.FinanceStockCostMethod == StockCostMethod.Usage, s.FinanceDeductSalesTax)
            : new BranchRules(false, true));
    }

    /// <summary>
    /// Whole months compare with the months before them and "1st to today" with the same days
    /// one month earlier; any other range compares with the same number of days before it.
    /// </summary>
    public static (DateOnly From, DateOnly To) PreviousPeriod(DateOnly from, DateOnly to)
    {
        if (from.Day == 1)
        {
            var months = (to.Year - from.Year) * 12 + to.Month - from.Month + 1;
            var endsMonth = to.AddDays(1).Day == 1;
            return (from.AddMonths(-months), endsMonth ? from.AddDays(-1) : to.AddMonths(-months));
        }

        var days = to.DayNumber - from.DayNumber + 1;
        return (from.AddDays(-days), from.AddDays(-1));
    }

    // ── Loading ──────────────────────────────────────────────────────────────

    private async Task<PeriodData> LoadAsync(
        Dictionary<Guid, BranchRules> branches, List<Guid> branchIds, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var data = new PeriodData();
        var start = RestaurantClock.StartOfDayUtc(from);
        var end = RestaurantClock.StartOfDayUtc(to.AddDays(1));

        await LoadSalesAsync(data, branches, branchIds, start, end, ct);
        await LoadStockAsync(data, branches, branchIds, start, end, ct);
        await LoadEntriesAsync(data, branchIds, from, to, ct);

        var tipsPaid = await _db.WaiterTips.AsNoTracking().IgnoreQueryFilters()
            .Where(t => branchIds.Contains(t.BranchId) && t.PayoutStatus == PayoutStatus.PaidOut
                && t.PaidOutAt >= start && t.PaidOutAt < end)
            .SumAsync(t => t.TipAmount, ct);
        data.Cash.Add(new CashRow("TIPSPAID", Unspecified, 0m, tipsPaid));
        return data;
    }

    private async Task LoadSalesAsync(
        PeriodData data, Dictionary<Guid, BranchRules> branches, List<Guid> branchIds, DateTime start, DateTime end, CancellationToken ct)
    {
        // Same rule as the sales report: a refunded payment was still settled on its day and
        // is taken off again on the day the money went back.
        var payments = await _db.Payments.AsNoTracking().IgnoreQueryFilters()
            .Where(p => branchIds.Contains(p.BranchId)
                && (p.Status == PaymentGatewayStatus.Paid || p.Status == PaymentGatewayStatus.Refunded)
                && (((p.SettledAt ?? p.CreatedAt) >= start && (p.SettledAt ?? p.CreatedAt) < end)
                    || (p.Status == PaymentGatewayStatus.Refunded
                        && (p.UpdatedAt ?? p.CreatedAt) >= start && (p.UpdatedAt ?? p.CreatedAt) < end)))
            .Select(p => new
            {
                p.BranchId,
                p.Method,
                p.BaseAmount,
                p.TipAmount,
                p.TotalAmount,
                p.Status,
                p.VerifiedBank,
                SettledAt = p.SettledAt ?? p.CreatedAt,
                RefundedAt = p.UpdatedAt ?? p.CreatedAt,
                // A bill's own totals carry its discount rules; older payments only have the order.
                Tax = p.Bill != null ? p.Bill.TaxTotal : p.Order.TaxTotal,
                Taxed = p.Bill != null
                    ? p.Bill.Subtotal + p.Bill.TaxTotal
                    : p.Order.Subtotal + p.Order.TaxTotal + p.Order.TakeawayFee
            })
            .ToListAsync(ct);

        foreach (var payment in payments)
        {
            // A discount lowers the tax in proportion, so apply the bill's tax share to what was paid.
            var tax = branches[payment.BranchId].DeductSalesTax && payment.Taxed > 0m
                ? payment.BaseAmount * payment.Tax / payment.Taxed
                : 0m;
            var method = payment.Method switch
            {
                PaymentMethod.Cash => FinancePaymentMethod.Cash.ToWire(),
                PaymentMethod.Telebirr => FinancePaymentMethod.Telebirr.ToWire(),
                PaymentMethod.Cbe => FinancePaymentMethod.Cbe.ToWire(),
                PaymentMethod.Boa or PaymentMethod.Dashen or PaymentMethod.Awash or PaymentMethod.Zemen or
                    PaymentMethod.CbeBirr or PaymentMethod.Siinqee or PaymentMethod.Ebirr or PaymentMethod.Wegagen or
                    PaymentMethod.Kaafi or PaymentMethod.Abay or PaymentMethod.Amhara or PaymentMethod.Bunna or
                    PaymentMethod.Zamzam or PaymentMethod.Hijra => payment.VerifiedBank ?? FinancePaymentMethod.Bank.ToWire(),
                _ => ArifPay
            };

            if (payment.SettledAt >= start && payment.SettledAt < end)
            {
                data.Sales.Add((RestaurantClock.ToLocalDay(payment.SettledAt), payment.BaseAmount, tax));
                data.Cash.Add(new CashRow("SALES", method, payment.BaseAmount, 0m));
                data.Cash.Add(new CashRow("TIPSRECEIVED", method, payment.TipAmount, 0m));
            }

            if (payment.Status == PaymentGatewayStatus.Refunded && payment.RefundedAt >= start && payment.RefundedAt < end)
            {
                data.Refunds.Add((RestaurantClock.ToLocalDay(payment.RefundedAt), payment.BaseAmount, tax));
                data.Cash.Add(new CashRow("REFUNDS", method, 0m, payment.TotalAmount));
            }
        }
    }

    private async Task LoadStockAsync(
        PeriodData data, Dictionary<Guid, BranchRules> branches, List<Guid> branchIds, DateTime start, DateTime end, CancellationToken ct)
    {
        var purchases = await _db.PurchaseReceipts.AsNoTracking().IgnoreQueryFilters()
            .Where(r => branchIds.Contains(r.BranchId) && r.ReceivedAt >= start && r.ReceivedAt < end)
            .Select(r => new { r.BranchId, r.ReceivedAt, r.TotalCost })
            .ToListAsync(ct);

        // A busy branch writes one movement per ingredient per dish, so let SQL add them up by day.
        var usage = await _db.StockTransactions.AsNoTracking().IgnoreQueryFilters()
            .Where(t => branchIds.Contains(t.BranchId) && UsageTypes.Contains(t.Type)
                && t.CreatedAt >= start && t.CreatedAt < end)
            .GroupBy(t => new { t.BranchId, Day = t.CreatedAt.AddHours(RestaurantClock.OffsetHours).Date })
            .Select(g => new { g.Key.BranchId, g.Key.Day, Cost = g.Sum(t => -t.QuantityDelta * t.UnitCost) })
            .ToListAsync(ct);

        data.StockPurchased = purchases.Sum(p => p.TotalCost);
        data.StockUsed = usage.Sum(u => u.Cost);
        data.StockCost.AddRange(purchases
            .Where(p => !branches[p.BranchId].UseStockUsage)
            .Select(p => (RestaurantClock.ToLocalDay(p.ReceivedAt), p.TotalCost)));
        data.StockCost.AddRange(usage
            .Where(u => branches[u.BranchId].UseStockUsage)
            .Select(u => (DateOnly.FromDateTime(u.Day), u.Cost)));

        // Inventory does not record how or when a delivery was paid, so treat it as paid on arrival.
        data.Cash.Add(new CashRow("STOCKPURCHASES", Unspecified, 0m, data.StockPurchased));
    }

    private async Task LoadEntriesAsync(PeriodData data, List<Guid> branchIds, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var entries = await _db.FinanceEntries.AsNoTracking().IgnoreQueryFilters()
            .Where(e => branchIds.Contains(e.BranchId) && e.VoidedAt == null
                && ((e.EntryDate >= from && e.EntryDate <= to) || (e.PaidOn >= from && e.PaidOn <= to)))
            .Select(e => new
            {
                e.CategoryId,
                CategoryName = e.Category.Name,
                CategoryNameAm = e.Category.NameAm,
                e.Category.Group,
                e.Type,
                e.EntryDate,
                e.PaidOn,
                e.PaymentMethod,
                e.Amount
            })
            .ToListAsync(ct);

        data.Entries = entries
            .Where(e => e.EntryDate >= from && e.EntryDate <= to)
            .Select(e => new EntryRow(e.CategoryId, e.CategoryName, e.CategoryNameAm, e.Type, e.Group, e.EntryDate, e.Amount))
            .ToList();

        data.Cash.AddRange(entries
            .Where(e => e.PaidOn >= from && e.PaidOn <= to)
            .Select(e =>
            {
                var method = e.PaymentMethod?.ToWire() ?? Unspecified;
                return e.Type == FinanceEntryType.Income
                    ? new CashRow("OTHERINCOME", method, e.Amount, 0m)
                    : new CashRow("EXPENSES", method, 0m, e.Amount);
            }));
    }

    // ── Calculation ──────────────────────────────────────────────────────────

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static ProfitStatementDto BuildStatement(PeriodData data)
    {
        decimal Group(FinanceCategoryGroup group) => data.Entries.Where(e => e.Group == group).Sum(e => e.Amount);

        // Round the inputs once and derive the rest, so the printed lines always add up.
        var gross = Round(data.Sales.Sum(s => s.Base));
        var refunds = Round(data.Refunds.Sum(r => r.Base));
        var tax = Round(data.Sales.Sum(s => s.Tax) - data.Refunds.Sum(r => r.Tax));
        var stock = Round(data.StockCost.Sum(s => s.Amount));
        var otherGoods = Group(FinanceCategoryGroup.CostOfGoods);
        var otherIncome = Group(FinanceCategoryGroup.OtherIncome);
        var payroll = Group(FinanceCategoryGroup.Payroll);
        var operating = Group(FinanceCategoryGroup.Operating);
        var taxAndFinance = Group(FinanceCategoryGroup.TaxAndFinance);

        var net = gross - refunds - tax;
        var goods = stock + otherGoods;
        var grossProfit = net - goods;
        var operatingProfit = grossProfit + otherIncome - payroll - operating;

        return new ProfitStatementDto
        {
            GrossSales = gross,
            Refunds = refunds,
            SalesTax = tax,
            NetSales = net,
            StockCost = stock,
            OtherCostOfGoods = otherGoods,
            CostOfGoods = goods,
            GrossProfit = grossProfit,
            OtherIncome = otherIncome,
            Payroll = payroll,
            Operating = operating,
            OperatingProfit = operatingProfit,
            TaxAndFinance = taxAndFinance,
            NetProfit = operatingProfit - taxAndFinance,
            TotalIncome = net + otherIncome,
            TotalExpenses = goods + payroll + operating + taxAndFinance
        };
    }

    private static FinanceRatiosDto BuildRatios(ProfitStatementDto s, int days)
    {
        if (s.NetSales <= 0m)
            return new FinanceRatiosDto();

        decimal Percent(decimal value) => Math.Round(value / s.NetSales * 100m, 1, MidpointRounding.AwayFromZero);

        // Costs that stay even when nothing is sold, less income that also arrives regardless.
        var fixedCosts = Math.Max(0m, s.Payroll + s.Operating + s.TaxAndFinance - s.OtherIncome);
        decimal? breakEven = s.GrossProfit > 0m ? Round(fixedCosts / (s.GrossProfit / s.NetSales)) : null;

        return new FinanceRatiosDto
        {
            GrossMargin = Percent(s.GrossProfit),
            NetMargin = Percent(s.NetProfit),
            FoodCost = Percent(s.CostOfGoods),
            LabourCost = Percent(s.Payroll),
            PrimeCost = Percent(s.CostOfGoods + s.Payroll),
            BreakEvenSales = breakEven,
            BreakEvenSalesPerDay = breakEven is { } sales ? Round(sales / days) : null
        };
    }

    private static List<FinanceCategoryAmountDto> BuildExpenses(PeriodData current, PeriodData previous)
    {
        var rows = BuildCategories(current, previous, FinanceEntryType.Expense);
        var stock = Round(current.StockCost.Sum(s => s.Amount));
        var previousStock = Round(previous.StockCost.Sum(s => s.Amount));
        if (stock != 0m || previousStock != 0m)
        {
            rows.Add(new FinanceCategoryAmountDto
            {
                Name = "Stock from inventory",
                NameAm = "ከመጋዘን የተገኘ እቃ",
                Group = FinanceCategoryGroup.CostOfGoods.ToWire(),
                Amount = stock,
                PreviousAmount = previousStock
            });
        }

        return rows.OrderByDescending(r => r.Amount).ThenBy(r => r.Name).ToList();
    }

    private static List<FinanceCategoryAmountDto> BuildCategories(PeriodData current, PeriodData previous, FinanceEntryType type)
    {
        // Cash-only money is neither income nor expense and is shown in the cash flow instead.
        static bool Counts(EntryRow row, FinanceEntryType type) => row.Type == type && row.Group != FinanceCategoryGroup.CashOnly;

        var now = current.Entries.Where(e => Counts(e, type)).ToLookup(e => e.CategoryId);
        var before = previous.Entries.Where(e => Counts(e, type)).ToLookup(e => e.CategoryId);

        return now.Select(g => g.Key).Union(before.Select(g => g.Key))
            .Select(id =>
            {
                var category = now[id].Concat(before[id]).First();
                return new FinanceCategoryAmountDto
                {
                    CategoryId = id,
                    Name = category.CategoryName,
                    NameAm = category.CategoryNameAm,
                    Group = category.Group.ToWire(),
                    Amount = now[id].Sum(e => e.Amount),
                    PreviousAmount = before[id].Sum(e => e.Amount)
                };
            })
            .OrderByDescending(r => r.Amount)
            .ThenBy(r => r.Name)
            .ToList();
    }

    private static List<FinancePointDto> BuildPoints(PeriodData data, DateOnly from, DateOnly to, bool monthly)
    {
        var income = new Dictionary<DateOnly, decimal>();
        var expenses = new Dictionary<DateOnly, decimal>();

        void Add(Dictionary<DateOnly, decimal> target, DateOnly day, decimal amount)
        {
            var key = monthly ? new DateOnly(day.Year, day.Month, 1) : day;
            target[key] = target.GetValueOrDefault(key) + amount;
        }

        foreach (var sale in data.Sales) Add(income, sale.Day, sale.Base - sale.Tax);
        foreach (var refund in data.Refunds) Add(income, refund.Day, refund.Tax - refund.Base);
        foreach (var stock in data.StockCost) Add(expenses, stock.Day, stock.Amount);
        foreach (var entry in data.Entries.Where(e => e.Group != FinanceCategoryGroup.CashOnly))
            Add(entry.Type == FinanceEntryType.Income ? income : expenses, entry.Day, entry.Amount);

        var points = new List<FinancePointDto>();
        for (var day = monthly ? new DateOnly(from.Year, from.Month, 1) : from; day <= to; day = monthly ? day.AddMonths(1) : day.AddDays(1))
        {
            var earned = Round(income.GetValueOrDefault(day));
            var spent = Round(expenses.GetValueOrDefault(day));
            points.Add(new FinancePointDto { Date = day, Income = earned, Expenses = spent, Profit = earned - spent });
        }

        return points;
    }

    private static CashFlowDto BuildCashFlow(List<CashRow> cash)
    {
        var moved = cash.Where(c => c.In != 0m || c.Out != 0m).ToList();
        var totalIn = Round(moved.Sum(c => c.In));
        var totalOut = Round(moved.Sum(c => c.Out));

        return new CashFlowDto
        {
            In = totalIn,
            Out = totalOut,
            Net = totalIn - totalOut,
            Lines = moved.GroupBy(c => c.Source)
                .Select(g => new CashFlowLineDto { Source = g.Key, In = Round(g.Sum(c => c.In)), Out = Round(g.Sum(c => c.Out)) })
                .OrderByDescending(l => l.In).ThenByDescending(l => l.Out)
                .ToList(),
            Methods = moved.GroupBy(c => c.Method)
                .Select(g => new CashFlowMethodDto { Method = g.Key, In = Round(g.Sum(c => c.In)), Out = Round(g.Sum(c => c.Out)) })
                .OrderByDescending(m => m.In + m.Out)
                .ToList()
        };
    }

    private async Task<FinancePositionDto> BuildPositionAsync(List<Guid> branchIds, CancellationToken ct)
    {
        var today = RestaurantClock.Today();
        var open = await _db.FinanceEntries.AsNoTracking().IgnoreQueryFilters()
            .Where(e => branchIds.Contains(e.BranchId) && e.VoidedAt == null && e.PaidOn == null)
            .Select(e => new { e.Type, e.DueDate, e.Amount })
            .ToListAsync(ct);
        var tips = await _db.WaiterTips.AsNoTracking().IgnoreQueryFilters()
            .Where(t => branchIds.Contains(t.BranchId) && t.PayoutStatus == PayoutStatus.Unsettled)
            .SumAsync(t => t.TipAmount, ct);
        // Negative balances are missing deliveries, not negative assets.
        // A store shared by several branches counts once here, in full.
        var stock = await _db.InventoryBalances.AsNoTracking()
            .Where(b => b.Quantity > 0m
                && (b.Location.AllBranches || b.Location.Branches.Any(l => branchIds.Contains(l.BranchId))))
            .SumAsync(b => b.Quantity * b.AverageCost, ct);

        return new FinancePositionDto
        {
            UnpaidExpenses = open.Where(e => e.Type == FinanceEntryType.Expense).Sum(e => e.Amount),
            OverdueExpenses = open.Where(e => e.Type == FinanceEntryType.Expense && e.DueDate < today).Sum(e => e.Amount),
            IncomeToCollect = open.Where(e => e.Type == FinanceEntryType.Income).Sum(e => e.Amount),
            TipsOwedToStaff = tips,
            StockValue = Round(stock)
        };
    }
}

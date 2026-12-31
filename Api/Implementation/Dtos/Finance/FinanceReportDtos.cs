namespace RestaurantManagement.Implementation.Dtos.Finance;

public class FinanceReportQuery
{
    /// <summary>First local day, inclusive.</summary>
    public DateOnly From { get; set; }

    /// <summary>Last local day, inclusive.</summary>
    public DateOnly To { get; set; }

    /// <summary>Combine every branch of the restaurant. Owner only.</summary>
    public bool AllBranches { get; set; }
}

/// <summary>
/// Profit statement, top to bottom:
/// NetSales − CostOfGoods = GrossProfit; + OtherIncome − Payroll − Operating = OperatingProfit;
/// − TaxAndFinance = NetProfit.
/// </summary>
public class ProfitStatementDto
{
    /// <summary>Food and drink payments settled in the period, tax included, tips excluded.</summary>
    public decimal GrossSales { get; init; }

    /// <summary>Food and drink money returned to customers, tax included, tips excluded.</summary>
    public decimal Refunds { get; init; }

    /// <summary>Tax inside the sales above, net of refunds. Zero when the restaurant keeps tax in sales.</summary>
    public decimal SalesTax { get; init; }

    public decimal NetSales { get; init; }

    /// <summary>Stock cost taken from the inventory module.</summary>
    public decimal StockCost { get; init; }

    /// <summary>Ingredient and packaging expenses entered by hand.</summary>
    public decimal OtherCostOfGoods { get; init; }

    public decimal CostOfGoods { get; init; }
    public decimal GrossProfit { get; init; }
    public decimal OtherIncome { get; init; }
    public decimal Payroll { get; init; }
    public decimal Operating { get; init; }
    public decimal OperatingProfit { get; init; }
    public decimal TaxAndFinance { get; init; }
    public decimal NetProfit { get; init; }

    /// <summary>NetSales + OtherIncome.</summary>
    public decimal TotalIncome { get; init; }

    /// <summary>Every cost in the statement.</summary>
    public decimal TotalExpenses { get; init; }
}

/// <summary>Percentages of net sales; null when nothing was sold.</summary>
public class FinanceRatiosDto
{
    public decimal? GrossMargin { get; init; }
    public decimal? NetMargin { get; init; }
    public decimal? FoodCost { get; init; }
    public decimal? LabourCost { get; init; }

    /// <summary>Food cost plus labour cost, the main health figure for a restaurant.</summary>
    public decimal? PrimeCost { get; init; }

    /// <summary>Net sales the period needed to cover its costs; null when it cannot be calculated.</summary>
    public decimal? BreakEvenSales { get; init; }

    public decimal? BreakEvenSalesPerDay { get; init; }
}

public class FinanceCategoryAmountDto
{
    /// <summary>Null for stock cost that comes from the inventory module.</summary>
    public Guid? CategoryId { get; init; }

    public string Name { get; init; } = string.Empty;
    public string? NameAm { get; init; }
    public string Group { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public decimal PreviousAmount { get; init; }
}

public class FinancePointDto
{
    /// <summary>The day, or the first day of the month when points are monthly.</summary>
    public DateOnly Date { get; init; }

    public decimal Income { get; init; }
    public decimal Expenses { get; init; }
    public decimal Profit { get; init; }
}

public class CashFlowLineDto
{
    /// <summary>SALES, REFUNDS, TIPSRECEIVED, OTHERINCOME, STOCKPURCHASES, EXPENSES or TIPSPAID.</summary>
    public string Source { get; init; } = string.Empty;

    public decimal In { get; init; }
    public decimal Out { get; init; }
}

public class CashFlowMethodDto
{
    /// <summary>CASH, BANK, TELEBIRR, CBE, ARIFPAY, OTHER or UNSPECIFIED (inventory purchases, tip payouts).</summary>
    public string Method { get; init; } = string.Empty;

    public decimal In { get; init; }
    public decimal Out { get; init; }
}

public class CashFlowDto
{
    public decimal In { get; init; }
    public decimal Out { get; init; }
    public decimal Net { get; init; }
    public List<CashFlowLineDto> Lines { get; init; } = new();
    public List<CashFlowMethodDto> Methods { get; init; } = new();
}

/// <summary>What the restaurant owns and owes right now, regardless of the report period.</summary>
public class FinancePositionDto
{
    public decimal UnpaidExpenses { get; init; }
    public decimal OverdueExpenses { get; init; }
    public decimal IncomeToCollect { get; init; }
    public decimal TipsOwedToStaff { get; init; }
    public decimal StockValue { get; init; }
}

public class FinanceReportDto
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public DateOnly PreviousFrom { get; init; }
    public DateOnly PreviousTo { get; init; }
    public bool AllBranches { get; init; }

    /// <summary>PURCHASES, USAGE, or MIXED when combined branches use different rules.</summary>
    public string StockCostMethod { get; init; } = string.Empty;

    /// <summary>Both stock figures, so the reader can see what the other rule would give.</summary>
    public decimal StockPurchased { get; init; }
    public decimal StockUsed { get; init; }

    public ProfitStatementDto Statement { get; init; } = new();
    public ProfitStatementDto Previous { get; init; } = new();
    public FinanceRatiosDto Ratios { get; init; } = new();
    public List<FinanceCategoryAmountDto> Expenses { get; init; } = new();
    public List<FinanceCategoryAmountDto> Income { get; init; } = new();

    /// <summary>True when <see cref="Points"/> holds one point per month instead of per day.</summary>
    public bool Monthly { get; init; }

    public List<FinancePointDto> Points { get; init; } = new();
    public CashFlowDto CashFlow { get; init; } = new();
    public FinancePositionDto Position { get; init; } = new();
}

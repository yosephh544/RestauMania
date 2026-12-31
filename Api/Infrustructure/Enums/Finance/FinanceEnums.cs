namespace RestaurantManagement.Infrustructure.Enums.Finance;

/// <summary>Direction of a finance entry or category.</summary>
public enum FinanceEntryType
{
    Expense = 1,
    Income = 2
}

/// <summary>
/// Where a category lands in the profit statement. Restaurants name and add categories
/// freely; the group is what lets the report calculate gross, operating and net profit.
/// </summary>
public enum FinanceCategoryGroup
{
    /// <summary>Ingredients, drinks and packaging bought outside the inventory module.</summary>
    CostOfGoods = 1,

    /// <summary>Salaries, wages, bonuses and staff benefits.</summary>
    Payroll = 2,

    /// <summary>Rent, electricity, water, repairs, marketing and other running costs.</summary>
    Operating = 3,

    /// <summary>Profit tax, licences, bank charges and loan interest.</summary>
    TaxAndFinance = 4,

    /// <summary>Income that does not come from orders, such as events or hall rental.</summary>
    OtherIncome = 5,

    /// <summary>
    /// Money that moves without being profit or loss: owner deposits and withdrawals,
    /// loans received and loan principal repaid. Counted in cash flow only.
    /// </summary>
    CashOnly = 6
}

/// <summary>How a finance entry was paid.</summary>
public enum FinancePaymentMethod
{
    Cash = 1,
    Bank = 2,
    Telebirr = 3,
    Cbe = 4,
    Other = 5
}

public enum RecurringFrequency
{
    Weekly = 1,
    Monthly = 2,
    Quarterly = 3,
    Yearly = 4
}

/// <summary>Which inventory figure the profit report uses as the cost of stock.</summary>
public enum StockCostMethod
{
    /// <summary>Everything received in the period. Works without recipes.</summary>
    Purchases = 1,

    /// <summary>Ingredients used by orders through recipes, plus waste and count corrections.</summary>
    Usage = 2
}

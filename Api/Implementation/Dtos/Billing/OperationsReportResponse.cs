namespace RestaurantManagement.Implementation.Dtos.Billing;

public class OperationsTopItem
{
    public Guid MenuItemId { get; init; }
    public string Name { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public int Orders { get; init; }

    /// <summary>What the item's lines sold for, tips excluded and rounded like the order base.</summary>
    public decimal Revenue { get; init; }

    /// <summary>Share of all items sold in the period, 0–100.</summary>
    public double SharePercentage { get; init; }
}

public class OperationsMenuItem
{
    public Guid MenuItemId { get; init; }
    public string Name { get; init; } = string.Empty;
}

/// <summary>Orders opened, items sold and sales booked in one local hour of the day.</summary>
public class OperationsHourBucket
{
    public int Hour { get; init; }
    public int Orders { get; init; }
    public int Items { get; init; }
    public decimal Revenue { get; init; }
}

/// <summary>One upcoming local day with expected demand from weekday averages and table bookings.</summary>
public class OperationsForecastDay
{
    /// <summary>Local calendar day, yyyy-MM-dd.</summary>
    public string Date { get; init; } = string.Empty;

    /// <summary>0 = Sunday … 6 = Saturday.</summary>
    public int DayOfWeek { get; init; }

    public double ExpectedOrders { get; init; }
    public double ExpectedCustomers { get; init; }
    public decimal ExpectedRevenue { get; init; }
    public int BookedParties { get; init; }
    public int BookedCustomers { get; init; }
}

/// <summary>A menu item ranked by ingredient-based profit margin.</summary>
public class OperationsMarginItem
{
    public Guid MenuItemId { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public decimal IngredientCost { get; init; }
    public decimal ProfitPerItem { get; init; }
    public decimal MarginPercent { get; init; }
    public int SoldQuantity { get; init; }
    public decimal EstimatedProfit { get; init; }
}

public class OperationsReportResponse
{
    /// <summary>Local hour (0–23) with the most non-cancelled orders in the period.</summary>
    public int? PeakHour { get; init; }
    public int PeakHourOrders { get; init; }
    public decimal PeakHourRevenue { get; init; }

    /// <summary>Busiest contiguous window around the peak hour: neighbours stay in while they keep at least half the peak volume.</summary>
    public int? RushStartHour { get; init; }
    public int? RushEndHour { get; init; }
    public int RushOrders { get; init; }

    /// <summary>Local calendar day (yyyy-MM-dd) with the most non-cancelled orders.</summary>
    public string? PeakDay { get; init; }
    public int PeakDayOrders { get; init; }

    public int ItemsSold { get; init; }
    public int NeverOrderedCount { get; init; }

    public List<OperationsTopItem> TopItems { get; init; } = new();
    public List<OperationsMenuItem> NeverOrderedItems { get; init; } = new();

    /// <summary>Every local hour from the first to the last hour with orders in the period.</summary>
    public List<OperationsHourBucket> Hourly { get; init; } = new();

    /// <summary>The next 7 local days (starting today): expected orders, customers and sales, plus bookings already taken.</summary>
    public List<OperationsForecastDay> Forecast { get; init; } = new();
    public int ForecastLookbackDays { get; init; }
    public int ForecastHistoryDays { get; init; }

    /// <summary>Whether the caller may see ingredient costs and margins (inventory.margin.view).</summary>
    public bool CanViewMargin { get; init; }

    /// <summary>Available menu items with a recipe and known ingredient cost, highest margin first.</summary>
    public List<OperationsMarginItem> MarginItems { get; init; } = new();

    public DateTime? PeriodFrom { get; init; }
    public DateTime? PeriodTo { get; init; }
}

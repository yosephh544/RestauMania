using RestaurantManagement.Implementation.Dtos.Finance;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Models.Finance;

namespace RestaurantManagement.Implementation.Services.Finance;

/// <summary>Validation, status and scheduling rules shared by the finance services.</summary>
internal static class FinanceRules
{
    public const string Paid = "PAID";
    public const string Unpaid = "UNPAID";
    public const string Overdue = "OVERDUE";
    public const string Voided = "VOIDED";

    private const decimal MaxAmount = 1_000_000_000m;

    public static TEnum Parse<TEnum>(string? value, string field) where TEnum : struct, Enum
    {
        // Enum.TryParse also accepts numbers, which are not part of the API contract.
        if (!string.IsNullOrWhiteSpace(value)
            && !char.IsDigit(value.Trim()[0])
            && Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed)
            && Enum.IsDefined(parsed))
            return parsed;

        throw new ValidationException(field,
            $"{field} must be one of: {string.Join(", ", Enum.GetValues<TEnum>().Select(v => v.ToWire()))}.");
    }

    public static decimal RequireAmount(decimal amount, string field = "Amount")
    {
        var rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded <= 0m)
            throw new ValidationException(field, "Enter an amount greater than zero.");
        if (rounded > MaxAmount)
            throw new ValidationException(field, "The amount is too large.");
        return rounded;
    }

    public static decimal NotNegative(decimal amount, string field)
    {
        var rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded < 0m)
            throw new ValidationException(field, "The amount cannot be negative.");
        if (rounded > MaxAmount)
            throw new ValidationException(field, "The amount is too large.");
        return rounded;
    }

    /// <summary>Money cannot already have moved on a future day.</summary>
    public static DateOnly RequirePaidDay(DateOnly day)
    {
        if (day > RestaurantClock.Today())
            throw new ValidationException("PaidOn", "The payment date cannot be in the future.");
        return day;
    }

    public static void EnsureGroupFits(FinanceEntryType type, FinanceCategoryGroup group)
    {
        var fits = group == FinanceCategoryGroup.CashOnly
            || (type == FinanceEntryType.Income) == (group == FinanceCategoryGroup.OtherIncome);
        if (!fits)
            throw new ValidationException("Group", "This group does not match the category type.");
    }

    public static string StatusOf(FinanceEntry entry, DateOnly today) =>
        entry.VoidedAt is not null ? Voided
        : entry.PaidOn is not null ? Paid
        : entry.DueDate is { } due && due < today ? Overdue
        : Unpaid;

    /// <summary>First scheduled date after <paramref name="current"/>, counted from the anchor.</summary>
    public static DateOnly NextDueDate(DateOnly anchor, DateOnly current, RecurringFrequency frequency)
    {
        if (frequency == RecurringFrequency.Weekly)
            return current.AddDays(7);

        var step = frequency switch
        {
            RecurringFrequency.Monthly => 1,
            RecurringFrequency.Quarterly => 3,
            RecurringFrequency.Yearly => 12,
            _ => throw new ArgumentOutOfRangeException(nameof(frequency), frequency, null)
        };

        // Always add to the anchor: 31 Jan → 28 Feb → 31 Mar, not 28 Mar.
        var months = step;
        while (anchor.AddMonths(months) <= current)
            months += step;
        return anchor.AddMonths(months);
    }

    public static FinanceEntryDto Map(FinanceEntry entry, DateOnly today, string? recordedBy = null) => new()
    {
        Id = entry.Id,
        Reference = entry.Reference,
        Type = entry.Type.ToWire(),
        CategoryId = entry.CategoryId,
        CategoryName = entry.Category.Name,
        CategoryNameAm = entry.Category.NameAm,
        CategoryGroup = entry.Category.Group.ToWire(),
        Description = entry.Description,
        Party = entry.Party,
        Amount = entry.Amount,
        EntryDate = entry.EntryDate,
        PaidOn = entry.PaidOn,
        DueDate = entry.DueDate,
        PaymentMethod = entry.PaymentMethod?.ToWire(),
        Status = StatusOf(entry, today),
        DocumentNumber = entry.DocumentNumber,
        Note = entry.Note,
        EmployeeId = entry.EmployeeId,
        PayPeriod = entry.PayPeriod,
        FromRecurring = entry.RecurringExpenseId is not null,
        RecordedBy = recordedBy,
        CreatedAt = entry.CreatedAt,
        VoidReason = entry.VoidReason
    };
}

using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Models.Common;

namespace RestaurantManagement.Infrustructure.Models.Finance;

/// <summary>Restaurant-defined expense or income heading, shared by every branch.</summary>
public class FinanceCategory : RestaurantScopedEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public string? NameAm { get; set; }
    public FinanceEntryType Type { get; set; }
    public FinanceCategoryGroup Group { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// One expense or income of a branch. Order sales, tips and inventory purchases are never
/// copied here; the report reads them from their own tables so nothing is counted twice.
/// Entries are voided instead of deleted so the money history stays complete.
/// </summary>
public class FinanceEntry : BranchScopedEntity
{
    public Guid Id { get; set; }

    /// <summary>Readable reference such as E-261231-003 (expense) or I-261231-001 (income).</summary>
    public string Reference { get; set; } = default!;

    public FinanceEntryType Type { get; set; }

    public Guid CategoryId { get; set; }
    public FinanceCategory Category { get; set; } = default!;

    public string Description { get; set; } = default!;

    /// <summary>Who was paid, or who paid the restaurant.</summary>
    public string? Party { get; set; }

    public decimal Amount { get; set; }

    /// <summary>Local calendar day the cost or income belongs to; drives the profit report.</summary>
    public DateOnly EntryDate { get; set; }

    /// <summary>Local calendar day the money moved; null while unpaid. Drives the cash flow.</summary>
    public DateOnly? PaidOn { get; set; }

    public FinancePaymentMethod? PaymentMethod { get; set; }

    /// <summary>When an unpaid entry should be settled.</summary>
    public DateOnly? DueDate { get; set; }

    /// <summary>Supplier invoice, bank slip or receipt number.</summary>
    public string? DocumentNumber { get; set; }

    public string? Note { get; set; }

    /// <summary>Set on salary payments.</summary>
    public Guid? EmployeeId { get; set; }
    public FinanceEmployee? Employee { get; set; }

    /// <summary>First day of the month a salary payment covers.</summary>
    public DateOnly? PayPeriod { get; set; }

    public decimal? BaseSalary { get; set; }
    public decimal? Bonus { get; set; }
    public decimal? Deduction { get; set; }

    /// <summary>Set when the entry was recorded from a recurring expense.</summary>
    public Guid? RecurringExpenseId { get; set; }
    public RecurringExpense? RecurringExpense { get; set; }

    /// <summary>Due date of the recurring expense this entry settles.</summary>
    public DateOnly? RecurringDueDate { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public DateTime? VoidedAt { get; set; }
    public Guid? VoidedByUserId { get; set; }
    public string? VoidReason { get; set; }
}

/// <summary>A bill that comes back on a schedule, such as rent, electricity or internet.</summary>
public class RecurringExpense : BranchScopedEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;

    public Guid CategoryId { get; set; }
    public FinanceCategory Category { get; set; } = default!;

    public string? Party { get; set; }

    /// <summary>Usual amount. The real amount is confirmed each time the bill is recorded.</summary>
    public decimal Amount { get; set; }

    public RecurringFrequency Frequency { get; set; } = RecurringFrequency.Monthly;

    /// <summary>First due date; later dates are counted from it so "the 31st" never drifts.</summary>
    public DateOnly AnchorDate { get; set; }

    public DateOnly NextDueDate { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

/// <summary>
/// Someone the branch pays. Kept apart from <c>User</c> because cleaners, guards and
/// other staff are paid without ever having a system account.
/// </summary>
public class FinanceEmployee : BranchScopedEntity
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = default!;
    public string? JobTitle { get; set; }
    public string? Phone { get; set; }
    public string? BankAccount { get; set; }
    public decimal MonthlySalary { get; set; }

    /// <summary>System account of the employee, when they have one.</summary>
    public Guid? UserId { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

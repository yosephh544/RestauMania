using System.ComponentModel.DataAnnotations;
using RestaurantManagement.Implementation.Dtos.Common;
using RestaurantManagement.Infrustructure.Common.Requests;

namespace RestaurantManagement.Implementation.Dtos.Finance;

// Enum values travel as upper-case member names, e.g. EXPENSE, COSTOFGOODS, MONTHLY.

public class FinanceCategoryDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? NameAm { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Group { get; init; } = string.Empty;
    public int SortOrder { get; init; }
    public bool IsActive { get; init; }
}

public class SaveFinanceCategoryRequest
{
    [Required, MaxLength(80)]
    public string Name { get; set; } = default!;

    [MaxLength(80)]
    public string? NameAm { get; set; }

    [Required]
    public string Type { get; set; } = default!;

    [Required]
    public string Group { get; set; } = default!;

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class FinanceEntryDto
{
    public Guid Id { get; init; }
    public string Reference { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public Guid CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string? CategoryNameAm { get; init; }
    public string CategoryGroup { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Party { get; init; }
    public decimal Amount { get; init; }
    public DateOnly EntryDate { get; init; }
    public DateOnly? PaidOn { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? PaymentMethod { get; init; }

    /// <summary>PAID, UNPAID, OVERDUE or VOIDED.</summary>
    public string Status { get; init; } = string.Empty;

    public string? DocumentNumber { get; init; }
    public string? Note { get; init; }
    public Guid? EmployeeId { get; init; }
    public DateOnly? PayPeriod { get; init; }
    public bool FromRecurring { get; init; }
    public string? RecordedBy { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? VoidReason { get; init; }
}

public class SaveFinanceEntryRequest
{
    public Guid CategoryId { get; set; }

    [MaxLength(200)]
    public string? Description { get; set; }

    [MaxLength(120)]
    public string? Party { get; set; }

    public decimal Amount { get; set; }

    /// <summary>Day the cost or income belongs to. Defaults to today.</summary>
    public DateOnly? EntryDate { get; set; }

    /// <summary>False records money still owed.</summary>
    public bool IsPaid { get; set; } = true;

    /// <summary>Day the money moved. Defaults to the entry date when paid.</summary>
    public DateOnly? PaidOn { get; set; }

    public string? PaymentMethod { get; set; }
    public DateOnly? DueDate { get; set; }

    [MaxLength(60)]
    public string? DocumentNumber { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }
}

public class SettleFinanceEntryRequest
{
    public DateOnly? PaidOn { get; set; }
    public string? PaymentMethod { get; set; }
}

public class VoidFinanceEntryRequest
{
    [MaxLength(300)]
    public string? Reason { get; set; }
}

public class FinanceEntriesQuery : PagedRequest
{
    public string? Type { get; set; }
    public Guid? CategoryId { get; set; }

    /// <summary>PAID, UNPAID, OVERDUE, VOIDED or ALL. Voided entries are hidden unless asked for.</summary>
    public string? Status { get; set; }

    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class FinanceEntryTotalsDto
{
    public decimal Expenses { get; init; }
    public decimal Income { get; init; }
    public decimal UnpaidExpenses { get; init; }
    public decimal UnpaidIncome { get; init; }
}

public class RecurringExpenseDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public Guid CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string? CategoryNameAm { get; init; }
    public string? Party { get; init; }
    public decimal Amount { get; init; }
    public string Frequency { get; init; } = string.Empty;
    public DateOnly NextDueDate { get; init; }
    public string? Note { get; init; }
    public bool IsActive { get; init; }

    /// <summary>True once the due date has arrived.</summary>
    public bool IsDue { get; init; }
}

public class SaveRecurringExpenseRequest : BranchTargetRequest
{
    [Required, MaxLength(120)]
    public string Name { get; set; } = default!;

    public Guid CategoryId { get; set; }

    [MaxLength(120)]
    public string? Party { get; set; }

    public decimal Amount { get; set; }

    [Required]
    public string Frequency { get; set; } = default!;

    public DateOnly NextDueDate { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>Records the bill that is due now, with the amount actually charged this time.</summary>
public class RecordRecurringExpenseRequest
{
    /// <summary>Due date the caller saw; rejects a repeated click after the schedule moved on.</summary>
    public DateOnly DueDate { get; set; }

    public decimal Amount { get; set; }
    public bool IsPaid { get; set; } = true;
    public DateOnly? PaidOn { get; set; }
    public string? PaymentMethod { get; set; }

    [MaxLength(60)]
    public string? DocumentNumber { get; set; }
}

public class SkipRecurringExpenseRequest
{
    public DateOnly DueDate { get; set; }
}

public class UpdateFinanceSettingsRequest : BranchTargetRequest
{
    /// <summary>PURCHASES or USAGE.</summary>
    [Required]
    public string StockCostMethod { get; set; } = default!;

    /// <summary>Leave tax charged on orders out of sales.</summary>
    public bool DeductSalesTax { get; set; }
}

public class FinanceSettingsDto
{
    /// <summary>PURCHASES or USAGE.</summary>
    [Required]
    public string StockCostMethod { get; set; } = default!;

    /// <summary>Leave tax charged on orders out of sales.</summary>
    public bool DeductSalesTax { get; set; }
}

public class FinanceEmployeeDto
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string? JobTitle { get; init; }
    public string? Phone { get; init; }
    public string? BankAccount { get; init; }
    public decimal MonthlySalary { get; init; }
    public bool HasAccount { get; init; }
    public bool IsActive { get; init; }
}

public class SaveFinanceEmployeeRequest
{
    [Required, MaxLength(120)]
    public string FullName { get; set; } = default!;

    [MaxLength(80)]
    public string? JobTitle { get; set; }

    [MaxLength(30)]
    public string? Phone { get; set; }

    [MaxLength(60)]
    public string? BankAccount { get; set; }

    public decimal MonthlySalary { get; set; }
    public bool IsActive { get; set; } = true;
}

public class PayrollLineDto
{
    public Guid EmployeeId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string? JobTitle { get; init; }
    public string? BankAccount { get; init; }
    public decimal BaseSalary { get; init; }
    public decimal Bonus { get; init; }
    public decimal Deduction { get; init; }
    public decimal NetPay { get; init; }

    /// <summary>Salary entry for the month; null while nothing has been recorded.</summary>
    public Guid? EntryId { get; init; }

    public string? Reference { get; init; }

    /// <summary>NOTRECORDED, UNPAID, OVERDUE or PAID.</summary>
    public string Status { get; init; } = string.Empty;

    public DateOnly? PaidOn { get; init; }
}

public class PayrollMonthDto
{
    /// <summary>First day of the month.</summary>
    public DateOnly Period { get; init; }

    public decimal Total { get; init; }
    public decimal Paid { get; init; }
    public decimal Remaining { get; init; }
    public List<PayrollLineDto> Lines { get; init; } = new();
}

public class PayrollLineInput
{
    public Guid EmployeeId { get; set; }
    public decimal Bonus { get; set; }
    public decimal Deduction { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }
}

public class RunPayrollRequest
{
    /// <summary>Any day of the month being paid.</summary>
    public DateOnly Period { get; set; }

    /// <summary>False records the salaries as owed.</summary>
    public bool IsPaid { get; set; } = true;

    public DateOnly? PaidOn { get; set; }
    public string? PaymentMethod { get; set; }
    public List<PayrollLineInput> Lines { get; set; } = new();
}

using RestaurantManagement.Implementation.Dtos.Finance;
using RestaurantManagement.Infrustructure.Common.Responses;

namespace RestaurantManagement.Implementation.Interfaces.Finance;

/// <summary>Categories, expense and income entries, recurring expenses and report rules.</summary>
public interface IFinanceService
{
    Task<List<FinanceCategoryDto>> GetCategoriesAsync(bool includeInactive, CancellationToken ct = default);
    Task<FinanceCategoryDto> CreateCategoryAsync(SaveFinanceCategoryRequest request, CancellationToken ct = default);
    Task<FinanceCategoryDto> UpdateCategoryAsync(Guid id, SaveFinanceCategoryRequest request, CancellationToken ct = default);

    Task<PagedResponse<FinanceEntryDto>> GetEntriesAsync(FinanceEntriesQuery query, CancellationToken ct = default);
    Task<FinanceEntryTotalsDto> GetEntryTotalsAsync(FinanceEntriesQuery query, CancellationToken ct = default);
    Task<FinanceEntryDto> CreateEntryAsync(SaveFinanceEntryRequest request, CancellationToken ct = default);
    Task<FinanceEntryDto> UpdateEntryAsync(Guid id, SaveFinanceEntryRequest request, CancellationToken ct = default);
    Task<FinanceEntryDto> SettleEntryAsync(Guid id, SettleFinanceEntryRequest request, CancellationToken ct = default);
    Task<FinanceEntryDto> VoidEntryAsync(Guid id, VoidFinanceEntryRequest request, CancellationToken ct = default);

    Task<List<RecurringExpenseDto>> GetRecurringAsync(CancellationToken ct = default);
    Task<RecurringExpenseDto> CreateRecurringAsync(SaveRecurringExpenseRequest request, CancellationToken ct = default);
    Task<RecurringExpenseDto> UpdateRecurringAsync(Guid id, SaveRecurringExpenseRequest request, CancellationToken ct = default);
    Task<FinanceEntryDto> RecordRecurringAsync(Guid id, RecordRecurringExpenseRequest request, CancellationToken ct = default);
    Task<RecurringExpenseDto> SkipRecurringAsync(Guid id, SkipRecurringExpenseRequest request, CancellationToken ct = default);

    Task<FinanceSettingsDto> GetSettingsAsync(CancellationToken ct = default);
    Task<FinanceSettingsDto> UpdateSettingsAsync(UpdateFinanceSettingsRequest request, CancellationToken ct = default);
}

/// <summary>Employees and monthly salary payments.</summary>
public interface IFinancePayrollService
{
    Task<List<FinanceEmployeeDto>> GetEmployeesAsync(CancellationToken ct = default);
    Task<FinanceEmployeeDto> CreateEmployeeAsync(SaveFinanceEmployeeRequest request, CancellationToken ct = default);
    Task<FinanceEmployeeDto> UpdateEmployeeAsync(Guid id, SaveFinanceEmployeeRequest request, CancellationToken ct = default);

    /// <summary>Adds the branch's active staff accounts that are not employees yet. Returns how many were added.</summary>
    Task<int> ImportStaffAsync(CancellationToken ct = default);

    Task<PayrollMonthDto> GetPayrollAsync(DateOnly period, CancellationToken ct = default);
    Task<PayrollMonthDto> RunPayrollAsync(RunPayrollRequest request, CancellationToken ct = default);
}

public interface IFinanceReportService
{
    Task<FinanceReportDto> GetReportAsync(FinanceReportQuery query, CancellationToken ct = default);
}

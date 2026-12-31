using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Api.Authorization;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.Finance;
using RestaurantManagement.Implementation.Interfaces.Finance;
using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Api.Controllers.Finance;

[ApiController]
[Authorize]
[RequireFinanceEnabled]
[Route("api/v1/finance")]
public class FinanceController : ApiControllerBase
{
    private readonly IFinanceService _finance;
    private readonly IFinancePayrollService _payroll;
    private readonly IFinanceReportService _reports;

    public FinanceController(IFinanceService finance, IFinancePayrollService payroll, IFinanceReportService reports)
    {
        _finance = finance;
        _payroll = payroll;
        _reports = reports;
    }

    // ── Categories ───────────────────────────────────────────────────────────

    [HttpGet("categories")]
    [Permission(Permissions.FinanceView)]
    public async Task<IActionResult> GetCategories([FromQuery] bool includeInactive, CancellationToken ct)
        => OkResponse(await _finance.GetCategoriesAsync(includeInactive, ct));

    [HttpPost("categories")]
    [Permission(Permissions.FinanceConfigure)]
    public async Task<IActionResult> CreateCategory([FromBody] SaveFinanceCategoryRequest request, CancellationToken ct)
        => CreatedResponse(await _finance.CreateCategoryAsync(request, ct), "Category created successfully.");

    [HttpPatch("categories/{id:guid}")]
    [Permission(Permissions.FinanceConfigure)]
    public async Task<IActionResult> UpdateCategory(Guid id, [FromBody] SaveFinanceCategoryRequest request, CancellationToken ct)
        => OkResponse(await _finance.UpdateCategoryAsync(id, request, ct), "Category updated successfully.");

    // ── Expenses and other income ────────────────────────────────────────────

    [HttpGet("entries")]
    [Permission(Permissions.FinanceView)]
    public async Task<IActionResult> GetEntries([FromQuery] FinanceEntriesQuery query, CancellationToken ct)
        => PagedOkResponse(await _finance.GetEntriesAsync(query, ct));

    [HttpGet("entries/totals")]
    [Permission(Permissions.FinanceView)]
    public async Task<IActionResult> GetEntryTotals([FromQuery] FinanceEntriesQuery query, CancellationToken ct)
        => OkResponse(await _finance.GetEntryTotalsAsync(query, ct));

    [HttpPost("entries")]
    [Permission(Permissions.FinanceRecord)]
    public async Task<IActionResult> CreateEntry([FromBody] SaveFinanceEntryRequest request, CancellationToken ct)
        => CreatedResponse(await _finance.CreateEntryAsync(request, ct), "Entry recorded successfully.");

    [HttpPatch("entries/{id:guid}")]
    [Permission(Permissions.FinanceRecord)]
    public async Task<IActionResult> UpdateEntry(Guid id, [FromBody] SaveFinanceEntryRequest request, CancellationToken ct)
        => OkResponse(await _finance.UpdateEntryAsync(id, request, ct), "Entry updated successfully.");

    [HttpPost("entries/{id:guid}/settle")]
    [Permission(Permissions.FinanceRecord)]
    public async Task<IActionResult> SettleEntry(Guid id, [FromBody] SettleFinanceEntryRequest request, CancellationToken ct)
        => OkResponse(await _finance.SettleEntryAsync(id, request, ct), "Entry marked as paid.");

    [HttpPost("entries/{id:guid}/void")]
    [Permission(Permissions.FinanceRecord)]
    public async Task<IActionResult> VoidEntry(Guid id, [FromBody] VoidFinanceEntryRequest request, CancellationToken ct)
        => OkResponse(await _finance.VoidEntryAsync(id, request, ct), "Entry voided.");

    // ── Recurring expenses ───────────────────────────────────────────────────

    [HttpGet("recurring")]
    [Permission(Permissions.FinanceView)]
    public async Task<IActionResult> GetRecurring(CancellationToken ct)
        => OkResponse(await _finance.GetRecurringAsync(ct));

    [HttpPost("recurring")]
    [Permission(Permissions.FinanceConfigure)]
    public async Task<IActionResult> CreateRecurring([FromBody] SaveRecurringExpenseRequest request, CancellationToken ct)
        => CreatedResponse(await _finance.CreateRecurringAsync(request, ct), "Recurring expense created successfully.");

    [HttpPatch("recurring/{id:guid}")]
    [Permission(Permissions.FinanceConfigure)]
    public async Task<IActionResult> UpdateRecurring(Guid id, [FromBody] SaveRecurringExpenseRequest request, CancellationToken ct)
        => OkResponse(await _finance.UpdateRecurringAsync(id, request, ct), "Recurring expense updated successfully.");

    [HttpPost("recurring/{id:guid}/record")]
    [Permission(Permissions.FinanceRecord)]
    public async Task<IActionResult> RecordRecurring(Guid id, [FromBody] RecordRecurringExpenseRequest request, CancellationToken ct)
        => CreatedResponse(await _finance.RecordRecurringAsync(id, request, ct), "Bill recorded successfully.");

    [HttpPost("recurring/{id:guid}/skip")]
    [Permission(Permissions.FinanceRecord)]
    public async Task<IActionResult> SkipRecurring(Guid id, [FromBody] SkipRecurringExpenseRequest request, CancellationToken ct)
        => OkResponse(await _finance.SkipRecurringAsync(id, request, ct), "Bill skipped.");

    // ── Payroll ──────────────────────────────────────────────────────────────

    [HttpGet("employees")]
    [Permission(Permissions.FinancePayroll)]
    public async Task<IActionResult> GetEmployees(CancellationToken ct)
        => OkResponse(await _payroll.GetEmployeesAsync(ct));

    [HttpPost("employees")]
    [Permission(Permissions.FinancePayroll)]
    public async Task<IActionResult> CreateEmployee([FromBody] SaveFinanceEmployeeRequest request, CancellationToken ct)
        => CreatedResponse(await _payroll.CreateEmployeeAsync(request, ct), "Employee added successfully.");

    [HttpPatch("employees/{id:guid}")]
    [Permission(Permissions.FinancePayroll)]
    public async Task<IActionResult> UpdateEmployee(Guid id, [FromBody] SaveFinanceEmployeeRequest request, CancellationToken ct)
        => OkResponse(await _payroll.UpdateEmployeeAsync(id, request, ct), "Employee updated successfully.");

    [HttpPost("employees/import")]
    [Permission(Permissions.FinancePayroll)]
    public async Task<IActionResult> ImportStaff(CancellationToken ct)
        => OkResponse(await _payroll.ImportStaffAsync(ct), "Staff accounts added.");

    [HttpGet("payroll")]
    [Permission(Permissions.FinancePayroll)]
    public async Task<IActionResult> GetPayroll([FromQuery] DateOnly period, CancellationToken ct)
        => OkResponse(await _payroll.GetPayrollAsync(period, ct));

    [HttpPost("payroll")]
    [Permission(Permissions.FinancePayroll)]
    public async Task<IActionResult> RunPayroll([FromBody] RunPayrollRequest request, CancellationToken ct)
        => CreatedResponse(await _payroll.RunPayrollAsync(request, ct), "Salaries recorded successfully.");

    // ── Report ───────────────────────────────────────────────────────────────

    [HttpGet("report")]
    [Permission(Permissions.FinanceReports)]
    public async Task<IActionResult> GetReport([FromQuery] FinanceReportQuery query, CancellationToken ct)
        => OkResponse(await _reports.GetReportAsync(query, ct));

    [HttpGet("settings")]
    [Permission(Permissions.FinanceConfigure)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
        => OkResponse(await _finance.GetSettingsAsync(ct));

    [HttpPut("settings")]
    [Permission(Permissions.FinanceConfigure)]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateFinanceSettingsRequest request, CancellationToken ct)
        => OkResponse(await _finance.UpdateSettingsAsync(request, ct), "Finance settings updated successfully.");
}

using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Finance;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Finance;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Extensions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Models.Finance;

namespace RestaurantManagement.Implementation.Services.Finance;

/// <summary>
/// Employees and monthly salaries. Each payment is an ordinary expense entry in a payroll
/// category, so the report needs no separate salary source.
/// </summary>
public class FinancePayrollService : IFinancePayrollService
{
    private const string NotRecorded = "NOTRECORDED";

    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IFinanceNumberService _numbers;
    private readonly ITenantContext _tenant;

    public FinancePayrollService(
        RestaurantDbContext db,
        ICurrentUserService currentUser,
        IFinanceNumberService numbers,
        ITenantContext tenant)
    {
        _db = db;
        _currentUser = currentUser;
        _numbers = numbers;
        _tenant = tenant;
    }

    public async Task<List<FinanceEmployeeDto>> GetEmployeesAsync(CancellationToken ct = default)
        => (await _db.FinanceEmployees.AsNoTracking()
                .OrderByDescending(e => e.IsActive)
                .ThenBy(e => e.FullName)
                .ToListAsync(ct))
            .Select(Map)
            .ToList();

    public async Task<FinanceEmployeeDto> CreateEmployeeAsync(SaveFinanceEmployeeRequest request, CancellationToken ct = default)
    {
        var employee = new FinanceEmployee { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow };
        Apply(employee, request);
        _db.FinanceEmployees.Add(employee);
        await _db.SaveChangesAsync(ct);
        return Map(employee);
    }

    public async Task<FinanceEmployeeDto> UpdateEmployeeAsync(Guid id, SaveFinanceEmployeeRequest request, CancellationToken ct = default)
    {
        var employee = await _db.FinanceEmployees.FirstOrDefaultAsync(e => e.Id == id, ct)
            ?? throw new NotFoundException("FinanceEmployee", id);
        Apply(employee, request);
        employee.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Map(employee);
    }

    public async Task<int> ImportStaffAsync(CancellationToken ct = default)
    {
        var known = await _db.FinanceEmployees.AsNoTracking()
            .Where(e => e.UserId != null)
            .Select(e => e.UserId!.Value)
            .ToListAsync(ct);
        var branchId = _tenant.BranchId;
        var staff = await _db.Users.AsNoTracking()
            .Where(u => u.IsActive && u.BranchId == branchId && !known.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName, u.Phone, Role = u.RoleEntity != null ? u.RoleEntity.Name : null })
            .ToListAsync(ct);

        // Owners take profit, not a salary; they can still be added by hand.
        var added = staff.Where(u => u.Role != Roles.Owner && u.Role != Roles.SuperAdmin).ToList();
        _db.FinanceEmployees.AddRange(added.Select(u => new FinanceEmployee
        {
            Id = Guid.NewGuid(),
            FullName = u.FullName,
            JobTitle = u.Role,
            Phone = u.Phone,
            UserId = u.Id,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        }));
        await _db.SaveChangesAsync(ct);
        return added.Count;
    }

    public async Task<PayrollMonthDto> GetPayrollAsync(DateOnly period, CancellationToken ct = default)
    {
        var month = FirstOfMonth(period);
        var today = RestaurantClock.Today();
        var entries = await _db.FinanceEntries.AsNoTracking()
            .Where(e => e.PayPeriod == month && e.EmployeeId != null && e.VoidedAt == null)
            .ToDictionaryAsync(e => e.EmployeeId!.Value, ct);
        var employees = await _db.FinanceEmployees.AsNoTracking().OrderBy(e => e.FullName).ToListAsync(ct);

        // People who left still show in the months they were paid.
        var lines = employees
            .Where(e => entries.ContainsKey(e.Id) || (e.IsActive && e.MonthlySalary > 0m))
            .Select(e =>
            {
                var entry = entries.GetValueOrDefault(e.Id);
                return new PayrollLineDto
                {
                    EmployeeId = e.Id,
                    FullName = e.FullName,
                    JobTitle = e.JobTitle,
                    BankAccount = e.BankAccount,
                    BaseSalary = entry?.BaseSalary ?? e.MonthlySalary,
                    Bonus = entry?.Bonus ?? 0m,
                    Deduction = entry?.Deduction ?? 0m,
                    NetPay = entry?.Amount ?? e.MonthlySalary,
                    EntryId = entry?.Id,
                    Reference = entry?.Reference,
                    Status = entry is null ? NotRecorded : FinanceRules.StatusOf(entry, today),
                    PaidOn = entry?.PaidOn
                };
            })
            .ToList();

        var total = lines.Sum(l => l.NetPay);
        var paid = lines.Where(l => l.PaidOn is not null).Sum(l => l.NetPay);
        return new PayrollMonthDto
        {
            Period = month,
            Total = total,
            Paid = paid,
            Remaining = total - paid,
            Lines = lines
        };
    }

    public async Task<PayrollMonthDto> RunPayrollAsync(RunPayrollRequest request, CancellationToken ct = default)
    {
        if (request.Lines is null || request.Lines.Count == 0)
            throw new ValidationException("Lines", "Choose at least one employee.");
        if (request.Lines.Select(l => l.EmployeeId).Distinct().Count() != request.Lines.Count)
            throw new ValidationException("Lines", "An employee appears more than once.");

        var today = RestaurantClock.Today();
        var month = FirstOfMonth(request.Period);
        if (month > FirstOfMonth(today))
            throw new ValidationException("Period", "Salaries can be recorded once the month has started.");

        var paidOn = request.IsPaid ? FinanceRules.RequirePaidDay(request.PaidOn ?? today) : (DateOnly?)null;
        var method = request.IsPaid ? FinanceService.ParseMethod(request.PaymentMethod) : (FinancePaymentMethod?)null;

        var category = await _db.FinanceCategories
            .Where(c => c.Group == FinanceCategoryGroup.Payroll && c.IsActive)
            .OrderBy(c => c.SortOrder)
            .FirstOrDefaultAsync(ct)
            ?? throw new ConflictException("Add an active expense category in the Staff pay group first (Finance setup).");

        var ids = request.Lines.Select(l => l.EmployeeId).ToList();
        var employees = await _db.FinanceEmployees.Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);
        var alreadyRecorded = await _db.FinanceEntries.AsNoTracking()
            .Where(e => e.PayPeriod == month && e.VoidedAt == null && e.EmployeeId != null && ids.Contains(e.EmployeeId.Value))
            .Select(e => e.EmployeeId!.Value)
            .ToListAsync(ct);

        // The cost belongs to the month worked: its last day, or today while it is running.
        var monthEnd = month.AddMonths(1).AddDays(-1);
        var entryDate = monthEnd > today ? today : monthEnd;

        var entries = new List<FinanceEntry>();
        foreach (var line in request.Lines)
        {
            if (!employees.TryGetValue(line.EmployeeId, out var employee))
                throw new NotFoundException("FinanceEmployee", line.EmployeeId);
            if (alreadyRecorded.Contains(employee.Id))
                throw new ConflictException($"{employee.FullName}'s salary for {month:MMMM yyyy} is already recorded.");

            var bonus = FinanceRules.NotNegative(line.Bonus, "Bonus");
            var deduction = FinanceRules.NotNegative(line.Deduction, "Deduction");
            var net = employee.MonthlySalary + bonus - deduction;
            if (net <= 0m)
                throw new ValidationException("Lines", $"{employee.FullName}'s pay must be greater than zero.");

            entries.Add(new FinanceEntry
            {
                Id = Guid.NewGuid(),
                Type = FinanceEntryType.Expense,
                CategoryId = category.Id,
                Category = category,
                Description = $"Salary {month:MMM yyyy}: {employee.FullName}",
                Party = employee.FullName,
                Amount = net,
                EntryDate = entryDate,
                PaidOn = paidOn,
                PaymentMethod = method,
                Note = line.Note.TrimToNull(),
                EmployeeId = employee.Id,
                PayPeriod = month,
                BaseSalary = employee.MonthlySalary,
                Bonus = bonus,
                Deduction = deduction,
                CreatedByUserId = _currentUser.UserId,
                CreatedAt = DateTime.UtcNow
            });
        }

        // Numbers are taken only after every line is valid, so a rejected run leaves no gaps.
        foreach (var entry in entries)
            entry.Reference = await _numbers.NextExpenseNumberAsync(ct);

        _db.FinanceEntries.AddRange(entries);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (FinanceSql.IsDuplicate(ex))
        {
            throw new ConflictException("One of these salaries was just recorded by someone else. Reload the page.");
        }

        return await GetPayrollAsync(month, ct);
    }

    private static DateOnly FirstOfMonth(DateOnly day) => new(day.Year, day.Month, 1);

    private static void Apply(FinanceEmployee employee, SaveFinanceEmployeeRequest request)
    {
        employee.FullName = request.FullName.TrimToNull() ?? throw new ValidationException("FullName", "Enter the employee's name.");
        employee.JobTitle = request.JobTitle.TrimToNull();
        employee.Phone = request.Phone.TrimToNull();
        employee.BankAccount = request.BankAccount.TrimToNull();
        employee.MonthlySalary = FinanceRules.NotNegative(request.MonthlySalary, "MonthlySalary");
        employee.IsActive = request.IsActive;
    }

    private static FinanceEmployeeDto Map(FinanceEmployee employee) => new()
    {
        Id = employee.Id,
        FullName = employee.FullName,
        JobTitle = employee.JobTitle,
        Phone = employee.Phone,
        BankAccount = employee.BankAccount,
        MonthlySalary = employee.MonthlySalary,
        HasAccount = employee.UserId is not null,
        IsActive = employee.IsActive
    };
}

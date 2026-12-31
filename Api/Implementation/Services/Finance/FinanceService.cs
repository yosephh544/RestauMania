using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Common;
using RestaurantManagement.Implementation.Dtos.Finance;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Finance;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Extensions;
using RestaurantManagement.Infrustructure.Common.Pagination;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Finance;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Finance;

namespace RestaurantManagement.Implementation.Services.Finance;

/// <summary>
/// Expenses and other income. Anything in a payroll category is visible only to people
/// holding finance.payroll, so a Manager can run daily expenses without seeing salaries.
/// </summary>
public class FinanceService : IFinanceService
{
    private readonly RestaurantDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IFinanceNumberService _numbers;

    public FinanceService(RestaurantDbContext db, ICurrentUserService currentUser, IFinanceNumberService numbers)
    {
        _db = db;
        _currentUser = currentUser;
        _numbers = numbers;
    }

    private bool CanSeePayroll => _currentUser.HasPermission(Permissions.FinancePayroll);

    // ── Categories ───────────────────────────────────────────────────────────

    public async Task<List<FinanceCategoryDto>> GetCategoriesAsync(bool includeInactive, CancellationToken ct = default)
    {
        var query = _db.FinanceCategories.AsNoTracking();
        if (!includeInactive)
            query = query.Where(c => c.IsActive);
        if (!CanSeePayroll)
            query = query.Where(c => c.Group != FinanceCategoryGroup.Payroll);

        return (await query.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct))
            .Select(MapCategory)
            .ToList();
    }

    public async Task<FinanceCategoryDto> CreateCategoryAsync(SaveFinanceCategoryRequest request, CancellationToken ct = default)
    {
        var category = new FinanceCategory { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow };
        await ApplyCategoryAsync(category, request, isNew: true, ct);
        _db.FinanceCategories.Add(category);
        await _db.SaveChangesAsync(ct);
        return MapCategory(category);
    }

    public async Task<FinanceCategoryDto> UpdateCategoryAsync(Guid id, SaveFinanceCategoryRequest request, CancellationToken ct = default)
    {
        var category = await _db.FinanceCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("FinanceCategory", id);
        await ApplyCategoryAsync(category, request, isNew: false, ct);
        category.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return MapCategory(category);
    }

    private async Task ApplyCategoryAsync(FinanceCategory category, SaveFinanceCategoryRequest request, bool isNew, CancellationToken ct)
    {
        var name = request.Name.TrimToNull() ?? throw new ValidationException("Name", "Enter a category name.");
        var type = FinanceRules.Parse<FinanceEntryType>(request.Type, "Type");
        var group = FinanceRules.Parse<FinanceCategoryGroup>(request.Group, "Group");
        FinanceRules.EnsureGroupFits(type, group);

        // Moving a used category into or out of payroll would expose salaries or hide expenses,
        // and flipping its type would turn past costs into income.
        if (!isNew && (type != category.Type
                || (group == FinanceCategoryGroup.Payroll) != (category.Group == FinanceCategoryGroup.Payroll)))
        {
            var used = await _db.FinanceEntries.IgnoreQueryFilters().AnyAsync(e => e.CategoryId == category.Id, ct)
                || await _db.RecurringExpenses.IgnoreQueryFilters().AnyAsync(r => r.CategoryId == category.Id, ct);
            if (used)
                throw new ConflictException("This category is already in use. Switch it off and add a new one instead.");
        }

        if (await _db.FinanceCategories.AnyAsync(c => c.Id != category.Id && c.Type == type && c.Name == name, ct))
            throw new ConflictException($"A category named '{name}' already exists.");

        category.Name = name;
        category.NameAm = request.NameAm.TrimToNull();
        category.Type = type;
        category.Group = group;
        category.SortOrder = request.SortOrder;
        category.IsActive = request.IsActive;
    }

    // ── Entries ──────────────────────────────────────────────────────────────

    public async Task<PagedResponse<FinanceEntryDto>> GetEntriesAsync(FinanceEntriesQuery query, CancellationToken ct = default)
    {
        var entries = Filter(query);
        var total = await entries.CountAsync(ct);
        var rows = await entries
            .Include(e => e.Category)
            .OrderByDescending(e => e.EntryDate)
            .ThenByDescending(e => e.CreatedAt)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(ct);

        var authorIds = rows.Where(e => e.CreatedByUserId != null).Select(e => e.CreatedByUserId!.Value).Distinct().ToList();
        var authors = await _db.Users.AsNoTracking()
            .Where(u => authorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var today = RestaurantClock.Today();
        return PagedResponse<FinanceEntryDto>.Ok(
            rows.Select(e => FinanceRules.Map(e, today,
                e.CreatedByUserId is { } author ? authors.GetValueOrDefault(author) : null)).ToList(),
            PaginationMeta.Create(query.Page, query.PageSize, total));
    }

    public async Task<FinanceEntryTotalsDto> GetEntryTotalsAsync(FinanceEntriesQuery query, CancellationToken ct = default)
    {
        var groups = await Filter(query)
            .Where(e => e.VoidedAt == null)
            .GroupBy(e => new { e.Type, IsPaid = e.PaidOn != null })
            .Select(g => new { g.Key.Type, g.Key.IsPaid, Amount = g.Sum(e => e.Amount) })
            .ToListAsync(ct);

        decimal Sum(FinanceEntryType type, bool unpaidOnly) =>
            groups.Where(g => g.Type == type && (!unpaidOnly || !g.IsPaid)).Sum(g => g.Amount);

        return new FinanceEntryTotalsDto
        {
            Expenses = Sum(FinanceEntryType.Expense, false),
            Income = Sum(FinanceEntryType.Income, false),
            UnpaidExpenses = Sum(FinanceEntryType.Expense, true),
            UnpaidIncome = Sum(FinanceEntryType.Income, true)
        };
    }

    private IQueryable<FinanceEntry> Filter(FinanceEntriesQuery query)
    {
        var entries = _db.FinanceEntries.AsNoTracking();

        if (!CanSeePayroll)
            entries = entries.Where(e => e.Category.Group != FinanceCategoryGroup.Payroll);

        if (!string.IsNullOrWhiteSpace(query.Type))
        {
            var type = FinanceRules.Parse<FinanceEntryType>(query.Type, "Type");
            entries = entries.Where(e => e.Type == type);
        }

        if (query.CategoryId is { } categoryId)
            entries = entries.Where(e => e.CategoryId == categoryId);
        if (query.From is { } from)
            entries = entries.Where(e => e.EntryDate >= from);
        if (query.To is { } to)
            entries = entries.Where(e => e.EntryDate <= to);

        var today = RestaurantClock.Today();
        entries = query.Status?.Trim().ToUpperInvariant() switch
        {
            null or "" => entries.Where(e => e.VoidedAt == null),
            QueryFilters.All => entries,
            FinanceRules.Paid => entries.Where(e => e.VoidedAt == null && e.PaidOn != null),
            FinanceRules.Unpaid => entries.Where(e => e.VoidedAt == null && e.PaidOn == null),
            FinanceRules.Overdue => entries.Where(e => e.VoidedAt == null && e.PaidOn == null && e.DueDate < today),
            FinanceRules.Voided => entries.Where(e => e.VoidedAt != null),
            _ => throw new ValidationException("Status", "Status must be PAID, UNPAID, OVERDUE, VOIDED or ALL.")
        };

        if (query.Search.TrimToNull() is { } search)
        {
            entries = entries.Where(e =>
                e.Reference.Contains(search)
                || e.Description.Contains(search)
                || (e.Party != null && e.Party.Contains(search))
                || (e.DocumentNumber != null && e.DocumentNumber.Contains(search)));
        }

        return entries;
    }

    public async Task<FinanceEntryDto> CreateEntryAsync(SaveFinanceEntryRequest request, CancellationToken ct = default)
    {
        var category = await RequireCategoryAsync(request.CategoryId, currentId: null, ct);
        var entry = new FinanceEntry
        {
            Id = Guid.NewGuid(),
            Type = category.Type,
            CreatedByUserId = _currentUser.UserId,
            CreatedAt = DateTime.UtcNow
        };
        Apply(entry, category, request);
        entry.Reference = await NextReferenceAsync(category.Type, ct);
        _db.FinanceEntries.Add(entry);
        await _db.SaveChangesAsync(ct);
        return FinanceRules.Map(entry, RestaurantClock.Today());
    }

    public async Task<FinanceEntryDto> UpdateEntryAsync(Guid id, SaveFinanceEntryRequest request, CancellationToken ct = default)
    {
        var entry = await LoadOpenEntryAsync(id, ct);
        if (entry.EmployeeId is not null)
            throw new ConflictException("Salary payments cannot be edited. Void this one and pay the salary again.");

        var category = await RequireCategoryAsync(request.CategoryId, entry.CategoryId, ct);
        if (category.Type != entry.Type)
            throw new ValidationException("CategoryId", "An expense cannot become income. Void it and record a new entry.");

        Apply(entry, category, request);
        entry.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return FinanceRules.Map(entry, RestaurantClock.Today());
    }

    public async Task<FinanceEntryDto> SettleEntryAsync(Guid id, SettleFinanceEntryRequest request, CancellationToken ct = default)
    {
        var entry = await LoadOpenEntryAsync(id, ct);
        if (entry.PaidOn is not null)
            throw new ConflictException("This entry is already paid.");

        entry.PaidOn = FinanceRules.RequirePaidDay(request.PaidOn ?? RestaurantClock.Today());
        entry.PaymentMethod = ParseMethod(request.PaymentMethod);
        entry.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return FinanceRules.Map(entry, RestaurantClock.Today());
    }

    public async Task<FinanceEntryDto> VoidEntryAsync(Guid id, VoidFinanceEntryRequest request, CancellationToken ct = default)
    {
        var entry = await LoadOpenEntryAsync(id, ct);
        entry.VoidReason = request.Reason.TrimToNull()
            ?? throw new ValidationException("Reason", "Enter why this entry is being voided.");
        entry.VoidedAt = DateTime.UtcNow;
        entry.VoidedByUserId = _currentUser.UserId;
        await _db.SaveChangesAsync(ct);
        return FinanceRules.Map(entry, RestaurantClock.Today());
    }

    private static void Apply(FinanceEntry entry, FinanceCategory category, SaveFinanceEntryRequest request)
    {
        entry.CategoryId = category.Id;
        entry.Category = category;
        entry.Description = request.Description.TrimToNull() ?? category.Name;
        entry.Party = request.Party.TrimToNull();
        entry.Amount = FinanceRules.RequireAmount(request.Amount);
        entry.EntryDate = request.EntryDate ?? RestaurantClock.Today();
        entry.DocumentNumber = request.DocumentNumber.TrimToNull();
        entry.Note = request.Note.TrimToNull();

        if (request.IsPaid)
        {
            entry.PaidOn = FinanceRules.RequirePaidDay(request.PaidOn ?? entry.EntryDate);
            entry.PaymentMethod = ParseMethod(request.PaymentMethod);
            entry.DueDate = null;
        }
        else
        {
            entry.PaidOn = null;
            entry.PaymentMethod = null;
            entry.DueDate = request.DueDate;
        }
    }

    // ── Recurring expenses ───────────────────────────────────────────────────

    public async Task<List<RecurringExpenseDto>> GetRecurringAsync(CancellationToken ct = default)
    {
        var query = _db.RecurringExpenses.AsNoTracking().Include(r => r.Category).AsQueryable();
        if (!CanSeePayroll)
            query = query.Where(r => r.Category.Group != FinanceCategoryGroup.Payroll);

        return (await query
                .OrderByDescending(r => r.IsActive)
                .ThenBy(r => r.NextDueDate)
                .ThenBy(r => r.Name)
                .ToListAsync(ct))
            .Select(MapRecurring)
            .ToList();
    }

    public async Task<RecurringExpenseDto> CreateRecurringAsync(SaveRecurringExpenseRequest request, CancellationToken ct = default)
    {
        var recurring = new RecurringExpense { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow };
        await ApplyRecurringAsync(recurring, request, ct);
        _db.RecurringExpenses.Add(recurring);
        await ApplyRecurringToOthersAsync(recurring, recurring.Name, request, ct);
        await _db.SaveChangesAsync(ct);
        return MapRecurring(recurring);
    }

    public async Task<RecurringExpenseDto> UpdateRecurringAsync(Guid id, SaveRecurringExpenseRequest request, CancellationToken ct = default)
    {
        var recurring = await LoadRecurringAsync(id, ct);
        var previousName = recurring.Name;
        await ApplyRecurringAsync(recurring, request, ct);
        recurring.UpdatedAt = DateTime.UtcNow;
        await ApplyRecurringToOthersAsync(recurring, previousName, request, ct);
        await _db.SaveChangesAsync(ct);
        return MapRecurring(recurring);
    }

    private async Task ApplyRecurringAsync(RecurringExpense recurring, SaveRecurringExpenseRequest request, CancellationToken ct)
    {
        var category = await RequireCategoryAsync(request.CategoryId, recurring.CategoryId, ct);
        if (category.Type != FinanceEntryType.Expense)
            throw new ValidationException("CategoryId", "Choose an expense category.");
        if (request.NextDueDate == default)
            throw new ValidationException("NextDueDate", "Choose the next due date.");

        recurring.Name = request.Name.TrimToNull() ?? throw new ValidationException("Name", "Enter a name.");
        recurring.CategoryId = category.Id;
        recurring.Category = category;
        recurring.Party = request.Party.TrimToNull();
        recurring.Amount = FinanceRules.RequireAmount(request.Amount);
        recurring.Frequency = FinanceRules.Parse<RecurringFrequency>(request.Frequency, "Frequency");
        if (recurring.NextDueDate != request.NextDueDate)
        {
            recurring.AnchorDate = request.NextDueDate;
            recurring.NextDueDate = request.NextDueDate;
        }
        recurring.Note = request.Note.TrimToNull();
        recurring.IsActive = request.IsActive;
    }

    /// <summary>
    /// Copies the bill to the other chosen branches. A branch that already has a bill of the same
    /// name gets the new details but keeps its own next due date, because it may have recorded
    /// or skipped a different number of bills.
    /// </summary>
    private async Task ApplyRecurringToOthersAsync(
        RecurringExpense source,
        string matchName,
        SaveRecurringExpenseRequest request,
        CancellationToken ct)
    {
        var others = await BranchTargets.ResolveOthersAsync(_db, _currentUser, request, Permissions.FinanceConfigure, ct);
        if (others.Count == 0)
            return;

        var ids = others.Select(b => b.Id).ToList();
        var existing = await _db.RecurringExpenses
            .IgnoreQueryFilters()
            .Where(r => ids.Contains(r.BranchId) && (r.Name == matchName || r.Name == source.Name))
            .ToListAsync(ct);

        foreach (var branch in others)
        {
            var target = existing
                .Where(r => r.BranchId == branch.Id)
                .OrderByDescending(r => string.Equals(r.Name, matchName, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(r => r.IsActive)
                .ThenBy(r => r.CreatedAt)
                .FirstOrDefault();
            if (target is null)
            {
                target = new RecurringExpense
                {
                    Id = Guid.NewGuid(),
                    BranchId = branch.Id,
                    AnchorDate = source.AnchorDate,
                    NextDueDate = source.NextDueDate,
                    CreatedAt = DateTime.UtcNow
                };
                _db.RecurringExpenses.Add(target);
            }
            else
                target.UpdatedAt = DateTime.UtcNow;

            target.Name = source.Name;
            target.CategoryId = source.CategoryId;
            target.Party = source.Party;
            target.Amount = source.Amount;
            target.Frequency = source.Frequency;
            target.Note = source.Note;
            target.IsActive = source.IsActive;
        }
    }

    public async Task<FinanceEntryDto> RecordRecurringAsync(Guid id, RecordRecurringExpenseRequest request, CancellationToken ct = default)
    {
        var recurring = await LoadRecurringAsync(id, ct);
        EnsureStillDue(recurring, request.DueDate);

        // A bill is recorded on its due date, or today when it is settled early.
        var today = RestaurantClock.Today();
        var entry = new FinanceEntry
        {
            Id = Guid.NewGuid(),
            Type = FinanceEntryType.Expense,
            RecurringExpenseId = recurring.Id,
            RecurringDueDate = recurring.NextDueDate,
            CreatedByUserId = _currentUser.UserId,
            CreatedAt = DateTime.UtcNow
        };
        var entryDate = recurring.NextDueDate > today ? today : recurring.NextDueDate;
        Apply(entry, recurring.Category, new SaveFinanceEntryRequest
        {
            Description = recurring.Name,
            Party = recurring.Party,
            Amount = request.Amount,
            EntryDate = entryDate,
            IsPaid = request.IsPaid,
            PaidOn = request.PaidOn ?? today,
            PaymentMethod = request.PaymentMethod,
            DueDate = recurring.NextDueDate,
            DocumentNumber = request.DocumentNumber,
            Note = recurring.Note
        });
        entry.Reference = await NextReferenceAsync(FinanceEntryType.Expense, ct);

        recurring.NextDueDate = FinanceRules.NextDueDate(recurring.AnchorDate, recurring.NextDueDate, recurring.Frequency);
        recurring.UpdatedAt = DateTime.UtcNow;
        _db.FinanceEntries.Add(entry);
        await SaveOnceAsync("This bill has already been recorded. Reload the page.", ct);
        return FinanceRules.Map(entry, today);
    }

    public async Task<RecurringExpenseDto> SkipRecurringAsync(Guid id, SkipRecurringExpenseRequest request, CancellationToken ct = default)
    {
        var recurring = await LoadRecurringAsync(id, ct);
        EnsureStillDue(recurring, request.DueDate);
        recurring.NextDueDate = FinanceRules.NextDueDate(recurring.AnchorDate, recurring.NextDueDate, recurring.Frequency);
        recurring.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return MapRecurring(recurring);
    }

    private static void EnsureStillDue(RecurringExpense recurring, DateOnly dueDate)
    {
        if (!recurring.IsActive)
            throw new ConflictException("This recurring expense is switched off.");
        if (recurring.NextDueDate != dueDate)
            throw new ConflictException("This bill has already been recorded. Reload the page.");
    }

    // ── Report rules ─────────────────────────────────────────────────────────

    public async Task<FinanceSettingsDto> GetSettingsAsync(CancellationToken ct = default)
        => MapSettings(await _db.RestaurantSettings.AsNoTracking().FirstOrDefaultAsync(ct) ?? new RestaurantSettings());

    public async Task<FinanceSettingsDto> UpdateSettingsAsync(UpdateFinanceSettingsRequest request, CancellationToken ct = default)
    {
        var method = FinanceRules.Parse<StockCostMethod>(request.StockCostMethod, "StockCostMethod");
        var settings = await _db.RestaurantSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new RestaurantSettings { Id = Guid.NewGuid() };
            _db.RestaurantSettings.Add(settings);
        }

        var others = await BranchTargets.ResolveOthersAsync(_db, _currentUser, request, Permissions.FinanceConfigure, ct);
        foreach (var target in (await BranchTargets.LoadSettingsAsync(_db, others, ct)).Prepend(settings))
        {
            target.FinanceStockCostMethod = method;
            target.FinanceDeductSalesTax = request.DeductSalesTax;
            target.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return MapSettings(settings);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>An inactive category stays usable only on the record that already has it.</summary>
    private async Task<FinanceCategory> RequireCategoryAsync(Guid id, Guid? currentId, CancellationToken ct)
    {
        var category = await _db.FinanceCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new ValidationException("CategoryId", "Choose a category.");
        if (!category.IsActive && category.Id != currentId)
            throw new ValidationException("CategoryId", "This category is switched off. Choose another one.");
        if (category.Group == FinanceCategoryGroup.Payroll && !CanSeePayroll)
            throw new ForbiddenException("You do not have permission to record salaries.");
        return category;
    }

    private async Task<FinanceEntry> LoadOpenEntryAsync(Guid id, CancellationToken ct)
    {
        var entry = await _db.FinanceEntries.Include(e => e.Category).FirstOrDefaultAsync(e => e.Id == id, ct);
        // Do not reveal that a hidden salary entry exists.
        if (entry is null || (entry.Category.Group == FinanceCategoryGroup.Payroll && !CanSeePayroll))
            throw new NotFoundException("FinanceEntry", id);
        if (entry.VoidedAt is not null)
            throw new ConflictException("This entry has been voided and can no longer change.");
        return entry;
    }

    private async Task<RecurringExpense> LoadRecurringAsync(Guid id, CancellationToken ct)
    {
        var recurring = await _db.RecurringExpenses.Include(r => r.Category).FirstOrDefaultAsync(r => r.Id == id, ct);
        if (recurring is null || (recurring.Category.Group == FinanceCategoryGroup.Payroll && !CanSeePayroll))
            throw new NotFoundException("RecurringExpense", id);
        return recurring;
    }

    private Task<string> NextReferenceAsync(FinanceEntryType type, CancellationToken ct) =>
        type == FinanceEntryType.Income ? _numbers.NextIncomeNumberAsync(ct) : _numbers.NextExpenseNumberAsync(ct);

    private async Task SaveOnceAsync(string duplicateMessage, CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (FinanceSql.IsDuplicate(ex))
        {
            throw new ConflictException(duplicateMessage);
        }
    }

    internal static FinancePaymentMethod ParseMethod(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? FinancePaymentMethod.Cash
            : FinanceRules.Parse<FinancePaymentMethod>(value, "PaymentMethod");

    private static FinanceSettingsDto MapSettings(RestaurantSettings settings) => new()
    {
        StockCostMethod = settings.FinanceStockCostMethod.ToWire(),
        DeductSalesTax = settings.FinanceDeductSalesTax
    };

    private static FinanceCategoryDto MapCategory(FinanceCategory category) => new()
    {
        Id = category.Id,
        Name = category.Name,
        NameAm = category.NameAm,
        Type = category.Type.ToWire(),
        Group = category.Group.ToWire(),
        SortOrder = category.SortOrder,
        IsActive = category.IsActive
    };

    private static RecurringExpenseDto MapRecurring(RecurringExpense recurring) => new()
    {
        Id = recurring.Id,
        Name = recurring.Name,
        CategoryId = recurring.CategoryId,
        CategoryName = recurring.Category.Name,
        CategoryNameAm = recurring.Category.NameAm,
        Party = recurring.Party,
        Amount = recurring.Amount,
        Frequency = recurring.Frequency.ToWire(),
        NextDueDate = recurring.NextDueDate,
        Note = recurring.Note,
        IsActive = recurring.IsActive,
        IsDue = recurring.IsActive && recurring.NextDueDate <= RestaurantClock.Today()
    };
}

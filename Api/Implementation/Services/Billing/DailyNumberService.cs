using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Implementation.Services.Billing;

public interface IDailyNumberService
{
    Task<string> NextOrderNumberAsync(CancellationToken ct = default);
    Task<string> NextBillNumberAsync(CancellationToken ct = default);
    Task<string> NextPurchaseNumberAsync(CancellationToken ct = default);
    Task<string> NextTransferNumberAsync(CancellationToken ct = default);
}

/// <summary>References for finance entries, e.g. E-261231-003 (expense) and I-261231-001 (income).</summary>
public interface IFinanceNumberService
{
    Task<string> NextExpenseNumberAsync(CancellationToken ct = default);
    Task<string> NextIncomeNumberAsync(CancellationToken ct = default);
}

/// <summary>
/// Allocates readable, per-day ticket numbers such as O-261122-017 and B-261122-004.
/// The counter row is incremented with a single atomic MERGE so concurrent
/// requests can never receive the same value.
/// </summary>
public class DailyNumberService : IDailyNumberService, IFinanceNumberService
{
    private const string OrderKind = "ORDER";
    private const string BillKind = "BILL";
    private const string PurchaseKind = "PURCHASE";
    private const string TransferKind = "TRANSFER";
    private const string ExpenseKind = "EXPENSE";
    private const string IncomeKind = "INCOME";

    private readonly RestaurantDbContext _db;
    private readonly ITenantContext _tenant;

    public DailyNumberService(RestaurantDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public Task<string> NextOrderNumberAsync(CancellationToken ct = default)
        => NextAsync(OrderKind, "O", ct);

    public Task<string> NextBillNumberAsync(CancellationToken ct = default)
        => NextAsync(BillKind, "B", ct);

    public Task<string> NextPurchaseNumberAsync(CancellationToken ct = default)
        => NextAsync(PurchaseKind, "P", ct);

    public Task<string> NextTransferNumberAsync(CancellationToken ct = default)
        => NextAsync(TransferKind, "T", ct);

    public Task<string> NextExpenseNumberAsync(CancellationToken ct = default)
        => NextAsync(ExpenseKind, "E", ct);

    public Task<string> NextIncomeNumberAsync(CancellationToken ct = default)
        => NextAsync(IncomeKind, "I", ct);

    private async Task<string> NextAsync(string kind, string prefix, CancellationToken ct)
    {
        if (_tenant.BranchId == Guid.Empty)
            throw new InvalidOperationException("A branch must be selected before allocating daily numbers.");

        var day = DateTime.Now.ToString("yyMMdd");

        // MERGE ... OUTPUT is not composable SQL, so run it directly on the
        // context connection instead of through EF's query pipeline.
        var connection = _db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                MERGE [daily_number_sequences] AS target
                USING (SELECT @branchId AS BranchId, @kind AS Kind, @day AS DayKey) AS source
                ON target.BranchId = source.BranchId AND target.Kind = source.Kind AND target.DayKey = source.DayKey
                WHEN MATCHED THEN UPDATE SET target.LastValue = target.LastValue + 1
                WHEN NOT MATCHED THEN INSERT (BranchId, Kind, DayKey, LastValue)
                    VALUES (source.BranchId, source.Kind, source.DayKey, 1)
                OUTPUT inserted.LastValue;
                """;
            command.Transaction = _db.Database.CurrentTransaction?.GetDbTransaction();

            var branchParam = command.CreateParameter();
            branchParam.ParameterName = "@branchId";
            branchParam.Value = _tenant.BranchId;
            command.Parameters.Add(branchParam);

            var kindParam = command.CreateParameter();
            kindParam.ParameterName = "@kind";
            kindParam.Value = kind;
            command.Parameters.Add(kindParam);

            var dayParam = command.CreateParameter();
            dayParam.ParameterName = "@day";
            dayParam.Value = day;
            command.Parameters.Add(dayParam);

            var result = await command.ExecuteScalarAsync(ct);
            var sequence = Convert.ToInt32(result);
            return $"{prefix}-{day}-{sequence:000}";
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }
}

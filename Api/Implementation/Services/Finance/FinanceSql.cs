using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace RestaurantManagement.Implementation.Services.Finance;

internal static class FinanceSql
{
    /// <summary>True when a unique index refused the row (SQL Server errors 2601 and 2627).</summary>
    public static bool IsDuplicate(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}

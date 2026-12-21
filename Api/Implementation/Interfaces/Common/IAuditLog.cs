namespace RestaurantManagement.Implementation.Interfaces.Common;

/// <summary>
/// Writes the audit trail to the rolling audit log file (logs/audit-YYYYMMDD.json), one JSON
/// line per event. Data changes are recorded automatically on every save; services call
/// <see cref="Security"/> for sign-ins, lockouts, resets and similar events, and
/// <see cref="Change"/> only for bulk updates that bypass the change tracker.
/// </summary>
public interface IAuditLog
{
    /// <summary>A created, updated or deleted record. Values must already be masked.</summary>
    void Change(string action, string entity, string entityId, Guid? restaurantId, Guid? branchId,
        IReadOnlyDictionary<string, object?> changes);

    /// <summary>A security event such as a sign-in, failure, lockout or access denial.</summary>
    void Security(string eventName, string outcome, string? username = null, Guid? userId = null, string? detail = null);
}

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RestaurantManagement.Implementation.Interfaces.Common;

namespace RestaurantManagement.Implementation.Services.Common.Auditing;

/// <summary>
/// Writes one audit line for every record created, updated or deleted through the
/// DbContext, so no service has to remember to log its changes. Changes are captured
/// before the save (when the old values are still known) and written only after the
/// save succeeds, so a failed or rolled-back save leaves no misleading entry.
/// Bulk ExecuteUpdate/ExecuteDelete calls bypass this and must call IAuditLog themselves.
/// </summary>
public sealed class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    public const string Masked = "***";
    private const int MaxTextLength = 1000;

    // Session tokens churn on every refresh (sign-ins are logged as security events), and
    // ticket counters change on every order; neither is a user's data change.
    private static readonly HashSet<string> SkippedEntities = new(StringComparer.Ordinal)
    {
        "RefreshToken",
        "DailyNumberSequence"
    };

    // Any property whose name contains one of these never has its value written out.
    private static readonly string[] SensitiveNameParts =
    {
        "password", "passcode", "hash", "secret", "token", "signature", "apikey", "privatekey"
    };

    private readonly IAuditLog _auditLog;
    private readonly ConditionalWeakTable<DbContext, List<Pending>> _pending = new();

    public AuditSaveChangesInterceptor(IAuditLog auditLog) => _auditLog = auditLog;

    private sealed record Pending(EntityEntry Entry, string Action, Dictionary<string, object?> Changes);

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Flush(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Flush(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => Discard(eventData.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Discard(eventData.Context);
        return Task.CompletedTask;
    }

    private void Capture(DbContext? context)
    {
        if (context is null) return;

        var pending = new List<Pending>();
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;
            if (SkippedEntities.Contains(entry.Metadata.ClrType.Name))
                continue;

            var changes = entry.State switch
            {
                EntityState.Added => entry.Properties
                    .Where(p => p.CurrentValue is not null)
                    .ToDictionary(p => p.Metadata.Name, p => Value(p.Metadata.Name, p.CurrentValue)),
                EntityState.Deleted => entry.Properties
                    .ToDictionary(p => p.Metadata.Name, p => Value(p.Metadata.Name, p.OriginalValue)),
                _ => entry.Properties
                    .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
                    .ToDictionary(p => p.Metadata.Name, p => (object?)new Dictionary<string, object?>
                    {
                        ["old"] = Value(p.Metadata.Name, p.OriginalValue),
                        ["new"] = Value(p.Metadata.Name, p.CurrentValue)
                    })
            };

            // A save that only touched unchanged values is not worth a line.
            if (entry.State == EntityState.Modified && changes.Count == 0)
                continue;

            var action = entry.State switch
            {
                EntityState.Added => "create",
                EntityState.Deleted => "delete",
                _ => "update"
            };
            pending.Add(new Pending(entry, action, changes));
        }

        lock (_pending)
        {
            _pending.AddOrUpdate(context, pending);
        }
    }

    private void Flush(DbContext? context)
    {
        if (context is null) return;

        List<Pending>? pending;
        lock (_pending)
        {
            if (!_pending.TryGetValue(context, out pending)) return;
            _pending.Remove(context);
        }

        foreach (var item in pending)
        {
            var entry = item.Entry;
            _auditLog.Change(
                item.Action,
                entry.Metadata.ClrType.Name,
                KeyOf(entry),
                GuidProperty(entry, "RestaurantId"),
                GuidProperty(entry, "BranchId"),
                item.Changes);
        }
    }

    private void Discard(DbContext? context)
    {
        if (context is null) return;
        lock (_pending)
        {
            _pending.Remove(context);
        }
    }

    /// <summary>Masks secrets and keeps long text and binary values out of the log.</summary>
    public static object? Value(string propertyName, object? value)
    {
        if (value is null) return null;
        if (IsSensitive(propertyName)) return Masked;

        return value switch
        {
            byte[] bytes => $"({bytes.Length} bytes)",
            string text when text.Length > MaxTextLength => text[..MaxTextLength] + "…",
            Enum e => e.ToString(),
            _ => value
        };
    }

    public static bool IsSensitive(string propertyName)
    {
        var name = propertyName.ToLowerInvariant();
        return SensitiveNameParts.Any(name.Contains)
               || name == "pin";
    }

    private static string KeyOf(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null) return string.Empty;
        return string.Join(",", key.Properties.Select(p => entry.Property(p.Name).CurrentValue?.ToString() ?? string.Empty));
    }

    private static Guid? GuidProperty(EntityEntry entry, string name)
    {
        var property = entry.Metadata.FindProperty(name);
        if (property is null) return null;
        var value = entry.State == EntityState.Deleted
            ? entry.Property(name).OriginalValue
            : entry.Property(name).CurrentValue;
        return value as Guid?;
    }
}

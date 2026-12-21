using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Implementation.Services.Common.Auditing;

/// <summary>
/// Audit events go to a dedicated logger category that the host routes to the audit file
/// only (see Program.cs). Who, where and from which address are added to every event.
/// </summary>
public sealed class AuditLog : IAuditLog
{
    /// <summary>Logger category the host sends to the audit file.</summary>
    public const string Category = "RestaurantManagement.Audit";

    private readonly ILogger _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditLog(ILoggerFactory loggerFactory, IHttpContextAccessor httpContextAccessor)
    {
        _logger = loggerFactory.CreateLogger(Category);
        _httpContextAccessor = httpContextAccessor;
    }

    public void Change(string action, string entity, string entityId, Guid? restaurantId, Guid? branchId,
        IReadOnlyDictionary<string, object?> changes)
    {
        using var scope = _logger.BeginScope(Context(restaurantId, branchId));
        _logger.LogInformation(
            "{AuditType}: {Action} {Entity} {EntityId} by {ActorName} ({ActorRole}) {@Changes}",
            "change", action, entity, entityId, ActorName(), ActorRole(), changes);
    }

    public void Security(string eventName, string outcome, string? username = null, Guid? userId = null, string? detail = null)
    {
        using var scope = _logger.BeginScope(Context(null, null));
        var level = string.Equals(outcome, "success", StringComparison.OrdinalIgnoreCase)
            ? LogLevel.Information
            : LogLevel.Warning;
        _logger.Log(level,
            "{AuditType}: {Event} {Outcome} for {Username} {TargetUserId} {Detail}",
            "security", eventName, outcome, username ?? ActorName(), userId, detail ?? string.Empty);
    }

    private Dictionary<string, object?> Context(Guid? restaurantId, Guid? branchId)
    {
        var http = _httpContextAccessor.HttpContext;
        var user = http?.User;
        return new Dictionary<string, object?>
        {
            ["ActorId"] = Claim(user, ClaimTypes.NameIdentifier) ?? (http is null ? "system" : "anonymous"),
            ["RestaurantId"] = restaurantId?.ToString() ?? Claim(user, TenantClaimNames.RestaurantId),
            ["BranchId"] = branchId?.ToString() ?? Claim(user, TenantClaimNames.BranchId),
            ["ClientIp"] = http?.Connection.RemoteIpAddress?.ToString(),
            ["Request"] = http is null ? null : $"{http.Request.Method} {http.Request.Path}",
            ["RequestId"] = http?.TraceIdentifier
        };
    }

    private string ActorName()
    {
        var http = _httpContextAccessor.HttpContext;
        return Claim(http?.User, ClaimTypes.Name) ?? (http is null ? "system" : "anonymous");
    }

    private string? ActorRole() => Claim(_httpContextAccessor.HttpContext?.User, ClaimTypes.Role);

    private static string? Claim(ClaimsPrincipal? user, string type) =>
        user?.Identity?.IsAuthenticated == true ? user.FindFirst(type)?.Value : null;
}

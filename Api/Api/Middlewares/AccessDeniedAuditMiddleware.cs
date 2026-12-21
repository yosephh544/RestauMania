using RestaurantManagement.Implementation.Interfaces.Common;

namespace RestaurantManagement.Api.Middlewares;

/// <summary>Records refused requests (not signed in, not allowed, rate limited) in the audit log.</summary>
public class AccessDeniedAuditMiddleware
{
    private readonly RequestDelegate _next;

    public AccessDeniedAuditMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, IAuditLog auditLog)
    {
        await _next(context);

        var eventName = context.Response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => "access.unauthenticated",
            StatusCodes.Status403Forbidden => "access.denied",
            StatusCodes.Status429TooManyRequests => "access.rate_limited",
            _ => null
        };

        if (eventName is not null)
            auditLog.Security(eventName, "refused", detail: $"{context.Request.Method} {context.Request.Path}");
    }
}

using RestaurantManagement.Api.Middlewares;

namespace RestaurantManagement.Api.Extensions;

/// <summary>
/// Extension methods for <see cref="WebApplication"/> used in Program.cs
/// to register middleware in a clean, readable pipeline.
/// </summary>
public static class ApplicationBuilderExtensions
{
    /// <summary>
    /// Registers the global exception handler middleware.
    /// Must be called before <c>UseRouting</c>, <c>UseAuthentication</c>, and
    /// <c>UseAuthorization</c> so it wraps the entire request pipeline.
    /// </summary>
    public static IApplicationBuilder UseGlobalExceptionHandler(this IApplicationBuilder app)
        => app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

    /// <summary>
    /// Writes every refused request (401, 403, 429) to the audit log. Registered before the
    /// exception handler so it sees the final status, whether set by the authorization
    /// middleware, a controller or an exception turned into an error response.
    /// </summary>
    public static IApplicationBuilder UseAccessDeniedAudit(this IApplicationBuilder app)
        => app.UseMiddleware<AccessDeniedAuditMiddleware>();

    /// <summary>
    /// Resolves the active restaurant/branch into the scoped tenant context.
    /// Must be called after <c>UseAuthentication</c> so JWT claims are available,
    /// and before <c>UseAuthorization</c> so filters apply to every query.
    /// </summary>
    public static IApplicationBuilder UseTenantResolution(this IApplicationBuilder app)
        => app.UseMiddleware<TenantResolutionMiddleware>();
}

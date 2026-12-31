using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantManagement.Api.Extensions;
using RestaurantManagement.Api.Json;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Implementation.Services.Common.Auditing;
using Serilog;
using Serilog.Events;
using Serilog.Filters;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

// Settings come from appsettings.{Environment}.json: Development on a developer's machine
// (see launchSettings.json), Production on the server. Environment variables override them.

// The first SuperAdmin. Used only when the database has no SuperAdmin yet: changing these
// later does not change an existing account.
const string superAdminUsername = "superadmin";
const string superAdminPassword = "P@ssw0rd";

if (!builder.Environment.IsDevelopment()
    && (builder.Configuration["Jwt:Key"]?.StartsWith("dev_only", StringComparison.OrdinalIgnoreCase) ?? false))
{
    throw new InvalidOperationException(
        "Jwt:Key is the development key from appsettings.Development.json. Set a private random key for this environment.");
}

// ── Logging ───────────────────────────────────────────────────────────────────
// Two rolling daily files under Logging:File:Directory (default <app>/logs):
//   audit-YYYYMMDD.json  one JSON line per data change or security event (who, what, when,
//                        where, old and new values with secrets masked)
//   app-YYYYMMDD.log     everything else: requests, warnings and errors
// The console keeps showing all of it while the app runs.
builder.Host.UseSerilog((context, _, logging) =>
{
    var configured = context.Configuration["Logging:File:Directory"];
    var directory = string.IsNullOrWhiteSpace(configured)
        ? Path.Combine(context.HostingEnvironment.ContentRootPath, "logs")
        : Path.GetFullPath(configured, context.HostingEnvironment.ContentRootPath);
    var auditDays = context.Configuration.GetValue("Logging:File:AuditRetainedDays", 365);
    var appDays = context.Configuration.GetValue("Logging:File:AppRetainedDays", 30);

    logging
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
        .MinimumLevel.Override("System", LogEventLevel.Warning)
        .MinimumLevel.Override(AuditLog.Category, LogEventLevel.Information)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.Logger(audit => audit
            .Filter.ByIncludingOnly(Matching.FromSource(AuditLog.Category))
            .WriteTo.File(
                new RenderedCompactJsonFormatter(),
                Path.Combine(directory, "audit-.json"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: auditDays,
                shared: true))
        .WriteTo.Logger(app => app
            .Filter.ByExcluding(Matching.FromSource(AuditLog.Category))
            .WriteTo.File(
                Path.Combine(directory, "app-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: appDays,
                shared: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}"));
});

// ── Application Services ──────────────────────────────────────────────────────
builder.Services.AddDatabase(builder.Configuration);
builder.Services.AddMemoryCache();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // X-Forwarded-For decides the client IP used by sign-in lockouts and rate limits, so it
    // is honoured only from the reverse proxies listed here (loopback is always trusted).
    // Anyone else who sends the header is ignored instead of being able to pick their own IP.
    foreach (var proxy in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    {
        if (System.Net.IPAddress.TryParse(proxy.Trim(), out var address))
            options.KnownProxies.Add(address);
        else
            throw new InvalidOperationException($"ForwardedHeaders:KnownProxies has an invalid IP address: '{proxy}'.");
    }

    foreach (var network in builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
    {
        if (Microsoft.AspNetCore.HttpOverrides.IPNetwork.TryParse(network.Trim(), out var parsed))
            options.KnownNetworks.Add(parsed);
        else
            throw new InvalidOperationException($"ForwardedHeaders:KnownNetworks has an invalid CIDR range: '{network}'.");
    }
});

builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
        ?? new[]
        {
            "http://196.190.251.194:4309",
            "http://localhost:4200",
            "https://localhost:4200",
            "http://localhost:4309",
            "https://localhost:4309"
        };

    options.AddPolicy("RmsPolicy", policy =>
    {
        policy
            .WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await context.HttpContext.Response.WriteAsJsonAsync(
            ApiResponse<object?>.Fail(
                "Too many attempts. Wait a minute and try again.",
                ErrorCodes.RateLimited),
            cancellationToken: token);
    };

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    // Fetching a sign-in key precedes every encrypted sign-in, so it gets its own
    // allowance instead of halving the "auth" one.
    options.AddPolicy("login-key", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    // Anonymous customer QR menu: browsing is generous, ordering is tight so a
    // public link cannot be used to flood a branch's order inbox.
    options.AddPolicy("public-menu", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("public-orders", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.AddPolicy("webhook", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddAuthorizationPolicies();

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
builder.Services.AddEndpointsApiExplorer();

// Swagger is a development-only tool; it is never registered or served in production.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSwaggerWithJwt();
}

// ─────────────────────────────────────────────────────────────────────────────

var app = builder.Build();

try
{
    await DatabaseSeeder.SeedAsync(app.Services, superAdminUsername, superAdminPassword);
}
catch (Exception ex)
{
    // Startup failures (e.g. the database is unreachable) go to the app log file too.
    app.Logger.LogCritical(ex, "Startup failed while preparing the database.");
    await Log.CloseAndFlushAsync();
    throw;
}

// ── Middleware pipeline ───────────────────────────────────────────────────────
// Outermost, so refused requests are recorded with their final status code.
app.UseAccessDeniedAudit();

// One line per request in the app log: method, path, final status, time taken.
// Outside the exception handler so handled errors are logged with their real status.
app.UseSerilogRequestLogging(options =>
    options.EnrichDiagnosticContext = (diagnostics, http) =>
    {
        diagnostics.Set("UserId", http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value);
        diagnostics.Set("ClientIp", http.Connection.RemoteIpAddress?.ToString());
    });

// Catches unhandled exceptions across all subsequent middleware
app.UseGlobalExceptionHandler();

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
    app.UseHsts();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    if (!app.Environment.IsDevelopment())
        headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    await next();
});

// Menu photos are written to wwwroot/uploads/menu at runtime.
app.UseStaticFiles();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "DafDine API v1.0");
        c.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();
app.UseCors("RmsPolicy");

app.UseAuthentication();
app.UseTenantResolution();
app.UseAuthorization();

app.MapControllers();

app.Run();

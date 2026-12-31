using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using RestaurantManagement.Implementation.Interfaces.Authentication;
using RestaurantManagement.Implementation.Interfaces.Authorization;
using RestaurantManagement.Implementation.Interfaces.Audit;
using RestaurantManagement.Implementation.Interfaces.Billing;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Services.Common.Auditing;
using RestaurantManagement.Implementation.Interfaces.Issues;
using RestaurantManagement.Implementation.Interfaces.Configuration;
using RestaurantManagement.Implementation.Interfaces.Finance;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Implementation.Interfaces.Stations;
using RestaurantManagement.Implementation.Interfaces.Tenancy;
using RestaurantManagement.Implementation.Interfaces.Menu;
using RestaurantManagement.Implementation.Interfaces.Orders;
using RestaurantManagement.Implementation.Interfaces.Payment;
using RestaurantManagement.Implementation.Interfaces.Shifts;
using RestaurantManagement.Implementation.Services.Audit;
using RestaurantManagement.Implementation.Services.Authentication;
using RestaurantManagement.Implementation.Services.Authorization;
using RestaurantManagement.Implementation.Services.Billing;
using RestaurantManagement.Implementation.Services.Issues;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Implementation.Services.Configuration;
using RestaurantManagement.Implementation.Services.Finance;
using RestaurantManagement.Implementation.Services.Inventory;
using RestaurantManagement.Implementation.Services.Stations;
using RestaurantManagement.Implementation.Services.Tenancy;
using RestaurantManagement.Implementation.Services.Menu;
using RestaurantManagement.Implementation.Services.Orders;
using RestaurantManagement.Implementation.Services.QrMenu;
using RestaurantManagement.Implementation.Interfaces.QrMenu;
using RestaurantManagement.Implementation.Services.Payment;
using RestaurantManagement.Implementation.Services.Shifts;
using RestaurantManagement.Infrustructure.Data;
using Microsoft.AspNetCore.Authorization;
using RestaurantManagement.Api.Authorization;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Tenancy;

namespace RestaurantManagement.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is not configured. Set it in appsettings.{Environment}.json or the ConnectionStrings__DefaultConnection environment variable.");

        // Every create, update and delete is written to the audit log file on save.
        services.AddHttpContextAccessor();
        services.AddSingleton<IAuditLog, AuditLog>();
        services.AddSingleton<AuditSaveChangesInterceptor>();

        services.AddDbContext<RestaurantDbContext>((provider, options) =>
            options.UseSqlServer(
                connectionString,
                sql => sql.MigrationsAssembly("RestaurantManagement.Api")
            )
            .AddInterceptors(provider.GetRequiredService<AuditSaveChangesInterceptor>())
        );
        return services;
    }

    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var secret = configuration["Jwt:Key"]?.Trim();
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32)
            throw new InvalidOperationException("Jwt:Key must be configured with at least 32 characters.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = configuration.GetValue<bool>("Jwt:RequireHttpsMetadata");
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidateIssuer = true,
                ValidIssuer = configuration["Jwt:Issuer"] ?? "RestaurantManagementApi",
                ValidateAudience = true,
                ValidAudience = configuration["Jwt:Audience"] ?? "RestaurantManagementClient",
                ValidateLifetime = true,
                RequireExpirationTime = true,
                RequireSignedTokens = true,
                ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                ClockSkew = TimeSpan.Zero
            };
            options.Events = new JwtBearerEvents
            {
                // Signature and expiry alone cannot tell that the user logged out or that the
                // account was locked down: check the server-side session as well.
                OnTokenValidated = async context =>
                {
                    var db = context.HttpContext.RequestServices.GetRequiredService<RestaurantDbContext>();
                    var issuedAt = context.SecurityToken switch
                    {
                        Microsoft.IdentityModel.JsonWebTokens.JsonWebToken jwt => jwt.IssuedAt,
                        System.IdentityModel.Tokens.Jwt.JwtSecurityToken jwt => jwt.IssuedAt,
                        _ => DateTime.MinValue
                    };
                    var failure = await SessionTokenValidator.ValidateAsync(
                        db, context.Principal!, issuedAt, context.HttpContext.RequestAborted);
                    if (failure is not null)
                        context.Fail(failure);
                }
            };
        });

        return services;
    }

    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "DafDine API",
                Version = "v1.0",
                Description = "DafDine v1.0 API — Authentication, Staff Management, Digital Menu, Orders, Kitchen KDS, Bar, ArifPay Payments, and Management Reports."
            });

            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token. Example: 'Bearer eyJhbGciOi...'",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey,
                Scheme = "Bearer"
            });

            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    Array.Empty<string>()
                }
            });
        });

        return services;
    }

    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddHttpContextAccessor();

        services.AddHttpClient<IBankReceiptVerifier, DirectBankReceiptVerifier>(client =>
        {
            client.Timeout = Timeout.InfiniteTimeSpan; // Per-bank deadlines include response bodies.
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            // Resolve through BankHostResolver: if the deployment's own DNS cannot
            // answer for a bank host, the receipt lookup still succeeds instead of
            // failing every Telebirr receipt on that server.
            ConnectCallback = async (context, ct) =>
            {
                var resolution = await BankHostResolver.ResolveAsync(context.DnsEndPoint.Host, ct);
                if (resolution.Addresses.Count == 0)
                    throw new HttpRequestException(resolution.Error ?? $"Could not resolve {context.DnsEndPoint.Host}.");
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(resolution.Addresses.ToArray(), context.DnsEndPoint.Port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        });

        // Common
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<IPlatformPaymentService, PlatformPaymentService>();

        // Domain Services
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<ILoginEnvelopeService, LoginEnvelopeService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IMenuService, MenuService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IQrMenuService, QrMenuService>();
        services.AddScoped<ITableBookingService, TableBookingService>();
        services.AddScoped<IStationService, StationService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IBankReachabilityService, BankReachabilityService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IBillingService, BillingService>();
        services.AddScoped<IDailyNumberService, DailyNumberService>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddScoped<IInventoryCatalogService, InventoryCatalogService>();
        services.AddScoped<IInventoryStockService, InventoryStockService>();
        services.AddScoped<IInventoryAdjustmentService, InventoryAdjustmentService>();
        services.AddScoped<IInventoryRecipeService, InventoryRecipeService>();
        services.AddScoped<IInventoryStoreService, InventoryStoreService>();
        services.AddScoped<IOrderInventoryService, InventoryConsumptionService>();
        services.AddScoped<IFinanceNumberService, DailyNumberService>();
        services.AddScoped<IFinanceService, FinanceService>();
        services.AddScoped<IFinancePayrollService, FinancePayrollService>();
        services.AddScoped<IFinanceReportService, FinanceReportService>();
        services.AddScoped<IIssueService, IssueService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IShiftService, ShiftService>();

        return services;
    }

    public static IServiceCollection AddAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            foreach (var field in typeof(Permissions).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                if (field.GetValue(null) is string permission)
                {
                    var policyName = $"permission:{permission}";
                    options.AddPolicy(policyName, policy =>
                        policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(permission)));
                }
            }
        });

        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        return services;
    }
}

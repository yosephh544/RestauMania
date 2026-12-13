using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Api.Authorization;

/// <summary>
/// Blocks every staff QR-order endpoint while the platform administrator has not
/// enabled online services (ordering and booking) for the restaurant, mirroring
/// <see cref="RequireInventoryEnabledAttribute"/>. The public ordering endpoints
/// apply the same switch themselves because they carry no tenant.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireOnlineServicesEnabledAttribute : TypeFilterAttribute
{
    public RequireOnlineServicesEnabledAttribute() : base(typeof(OnlineServicesEnabledFilter)) { }
}

public sealed class OnlineServicesEnabledFilter : IAsyncActionFilter
{
    private readonly RestaurantDbContext _db;
    private readonly ITenantContext _tenant;

    public OnlineServicesEnabledFilter(RestaurantDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var ct = context.HttpContext.RequestAborted;

        // Restaurant.OnlineServicesAllowed is the single switch for the whole tenant,
        // resolved from the signed branch like the inventory gate.
        var enabled = _tenant.BranchId != Guid.Empty && await _db.Branches
            .IgnoreQueryFilters()
            .Where(b => b.Id == _tenant.BranchId)
            .Join(
                _db.Restaurants.IgnoreQueryFilters(),
                branch => branch.RestaurantId,
                restaurant => restaurant.Id,
                (_, restaurant) => restaurant.OnlineServicesAllowed)
            .FirstOrDefaultAsync(ct);

        if (!enabled)
        {
            context.Result = new ConflictObjectResult(
                ApiResponse<object?>.Fail(
                    "Online ordering and booking are disabled for this restaurant.",
                    "ONLINE_SERVICES_DISABLED"));
            return;
        }

        await next();
    }
}

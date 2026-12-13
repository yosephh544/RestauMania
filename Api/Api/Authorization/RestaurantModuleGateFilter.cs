using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Tenancy;

namespace RestaurantManagement.Api.Authorization;

/// <summary>
/// Shared gate for modules the platform administrator switches on per restaurant.
/// The switch is resolved from the signed branch, so stale or missing settings rows
/// can never hide or reveal the module, and requests without a tenant are refused.
/// </summary>
public abstract class RestaurantModuleGateFilter : IAsyncActionFilter
{
    private readonly RestaurantDbContext _db;
    private readonly ITenantContext _tenant;

    protected RestaurantModuleGateFilter(RestaurantDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    /// <summary>The restaurant flag that turns the module on.</summary>
    protected abstract Expression<Func<Restaurant, bool>> IsEnabled { get; }

    protected abstract string DisabledMessage { get; }

    protected abstract string DisabledErrorCode { get; }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var ct = context.HttpContext.RequestAborted;

        var enabled = _tenant.BranchId != Guid.Empty && await _db.Branches
            .IgnoreQueryFilters()
            .Where(b => b.Id == _tenant.BranchId)
            .Join(
                _db.Restaurants.IgnoreQueryFilters(),
                branch => branch.RestaurantId,
                restaurant => restaurant.Id,
                (_, restaurant) => restaurant)
            .Select(IsEnabled)
            .FirstOrDefaultAsync(ct);

        if (!enabled)
        {
            context.Result = new ConflictObjectResult(
                ApiResponse<object?>.Fail(DisabledMessage, DisabledErrorCode));
            return;
        }

        await next();
    }
}

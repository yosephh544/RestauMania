using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Tenancy;

namespace RestaurantManagement.Api.Authorization;

/// <summary>
/// Blocks every staff QR-order and booking endpoint while the platform administrator
/// has not enabled online services for the restaurant. The public ordering endpoints
/// apply the same switch themselves because they carry no tenant.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireOnlineServicesEnabledAttribute : TypeFilterAttribute
{
    public RequireOnlineServicesEnabledAttribute() : base(typeof(OnlineServicesEnabledFilter)) { }
}

public sealed class OnlineServicesEnabledFilter : RestaurantModuleGateFilter
{
    public OnlineServicesEnabledFilter(RestaurantDbContext db, ITenantContext tenant) : base(db, tenant) { }

    protected override Expression<Func<Restaurant, bool>> IsEnabled => restaurant => restaurant.OnlineServicesAllowed;

    protected override string DisabledMessage => "Online ordering and booking are disabled for this restaurant.";

    protected override string DisabledErrorCode => ErrorCodes.OnlineServicesDisabled;
}

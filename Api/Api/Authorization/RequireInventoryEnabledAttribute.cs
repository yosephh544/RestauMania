using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Tenancy;

namespace RestaurantManagement.Api.Authorization;

/// <summary>
/// Blocks every inventory endpoint while the platform administrator has withdrawn
/// the module for the restaurant, so hidden menus cannot be reached by calling the
/// API directly.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireInventoryEnabledAttribute : TypeFilterAttribute
{
    public RequireInventoryEnabledAttribute() : base(typeof(InventoryEnabledFilter)) { }
}

public sealed class InventoryEnabledFilter : RestaurantModuleGateFilter
{
    public InventoryEnabledFilter(RestaurantDbContext db, ITenantContext tenant) : base(db, tenant) { }

    protected override Expression<Func<Restaurant, bool>> IsEnabled => restaurant => restaurant.InventoryAllowed;

    protected override string DisabledMessage => "The inventory module is disabled for this restaurant.";

    protected override string DisabledErrorCode => ErrorCodes.InventoryDisabled;
}

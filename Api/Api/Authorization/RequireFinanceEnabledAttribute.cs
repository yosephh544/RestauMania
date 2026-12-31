using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Tenancy;

namespace RestaurantManagement.Api.Authorization;

/// <summary>
/// Blocks every finance endpoint while the platform administrator has not enabled the
/// module for the restaurant, so hidden menus cannot be reached by calling the API directly.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireFinanceEnabledAttribute : TypeFilterAttribute
{
    public RequireFinanceEnabledAttribute() : base(typeof(FinanceEnabledFilter)) { }
}

public sealed class FinanceEnabledFilter : RestaurantModuleGateFilter
{
    public FinanceEnabledFilter(RestaurantDbContext db, ITenantContext tenant) : base(db, tenant) { }

    protected override Expression<Func<Restaurant, bool>> IsEnabled => restaurant => restaurant.FinanceAllowed;

    protected override string DisabledMessage => "The finance module is disabled for this restaurant.";

    protected override string DisabledErrorCode => ErrorCodes.FinanceDisabled;
}

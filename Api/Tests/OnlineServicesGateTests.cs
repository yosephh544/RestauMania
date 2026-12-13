using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Api.Authorization;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using Xunit;

namespace RestaurantManagement.Tests;

public sealed class OnlineServicesGateTests
{
    private static async Task<(IActionResult? Result, bool NextCalled)> RunFilterAsync(
        bool restaurantAllowed, bool withTenant = true)
    {
        await using var db = new RestaurantDbContext(new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseInMemoryDatabase("OnlineServicesGate_" + Guid.NewGuid().ToString("N")).Options);

        var restaurantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        db.Restaurants.Add(new Restaurant
        {
            Id = restaurantId, Name = "Test Restaurant", Slug = "test-restaurant",
            IsActive = true, OnlineServicesAllowed = restaurantAllowed
        });
        db.Branches.Add(new Branch
        {
            Id = branchId, RestaurantId = restaurantId, Name = "Main", Code = "MAIN", IsActive = true
        });
        await db.SaveChangesAsync();

        var tenant = new TenantContext();
        if (withTenant) tenant.Set(restaurantId, branchId, isSuperAdmin: false);

        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var executing = new ActionExecutingContext(
            actionContext, Array.Empty<IFilterMetadata>(), new Dictionary<string, object?>(), controller: null!);

        var nextCalled = false;
        await new OnlineServicesEnabledFilter(db, tenant).OnActionExecutionAsync(executing, () =>
        {
            nextCalled = true;
            return Task.FromResult<ActionExecutedContext>(null!);
        });

        return (executing.Result, nextCalled);
    }

    [Fact]
    public async Task AllowsRequest_WhenQrMenuEnabled()
    {
        var (result, nextCalled) = await RunFilterAsync(restaurantAllowed: true);

        Assert.Null(result);
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task RejectsRequest_WhenQrMenuDisabled()
    {
        var (result, nextCalled) = await RunFilterAsync(restaurantAllowed: false);

        var conflict = Assert.IsType<ConflictObjectResult>(result);
        var body = Assert.IsType<ApiResponse<object?>>(conflict.Value);
        Assert.Equal("ONLINE_SERVICES_DISABLED", body.ErrorCode);
        Assert.False(nextCalled);
    }

    [Fact]
    public async Task RejectsRequest_WhenNoTenantIsResolved()
    {
        var (result, nextCalled) = await RunFilterAsync(restaurantAllowed: true, withTenant: false);

        Assert.IsType<ConflictObjectResult>(result);
        Assert.False(nextCalled);
    }
}

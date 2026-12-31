using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Api.Controllers.Platform;

/// <summary>Store setup of any restaurant, managed by the SuperAdmin. The route selects the restaurant.</summary>
[ApiController]
[Authorize(Roles = Roles.SuperAdmin)]
[Route("api/v1/platform/restaurants/{restaurantId:guid}/stores")]
public class PlatformStoresController : ApiControllerBase
{
    private readonly IInventoryStoreService _stores;

    public PlatformStoresController(IInventoryStoreService stores) => _stores = stores;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
        => OkResponse(await _stores.GetAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveInventoryStoreRequest request, CancellationToken ct)
        => CreatedResponse(await _stores.CreateAsync(request, ct), "Store created successfully.");

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveInventoryStoreRequest request, CancellationToken ct)
        => OkResponse(await _stores.UpdateAsync(id, request, ct), "Store updated successfully.");

    // Not named branchId, which would switch the whole request to that branch.
    [HttpPut("branches/{targetBranchId:guid}")]
    public async Task<IActionResult> SetBranchStores(
        Guid targetBranchId, [FromBody] SetBranchStoresRequest request, CancellationToken ct)
        => OkResponse(await _stores.SetBranchStoresAsync(targetBranchId, request, ct), "Branch stores updated successfully.");
}

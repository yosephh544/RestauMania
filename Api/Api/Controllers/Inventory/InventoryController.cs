using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Api.Authorization;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Api.Controllers.Inventory;

[ApiController]
[Authorize]
[RequireInventoryEnabled]
[Route("api/v1/inventory")]
public class InventoryController : ApiControllerBase
{
    private readonly IInventoryCatalogService _catalog;
    private readonly IInventoryStockService _stock;
    private readonly IInventoryRecipeService _recipes;
    private readonly IInventoryStoreService _stores;
    private readonly IInventoryAdjustmentService _adjustments;

    public InventoryController(
        IInventoryCatalogService catalog,
        IInventoryStockService stock,
        IInventoryRecipeService recipes,
        IInventoryStoreService stores,
        IInventoryAdjustmentService adjustments)
    {
        _catalog = catalog;
        _stock = stock;
        _recipes = recipes;
        _stores = stores;
        _adjustments = adjustments;
    }

    [HttpGet("categories")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetCategories([FromQuery] bool includeInactive, CancellationToken ct)
        => OkResponse(await _catalog.GetCategoriesAsync(includeInactive, ct));

    [HttpPost("categories")]
    [Permission(Permissions.InventoryItemsManage)]
    public async Task<IActionResult> CreateCategory([FromBody] SaveInventoryCategoryRequest request, CancellationToken ct)
        => CreatedResponse(await _catalog.CreateCategoryAsync(request, ct), "Inventory category created successfully.");

    [HttpPatch("categories/{id:guid}")]
    [Permission(Permissions.InventoryItemsManage)]
    public async Task<IActionResult> UpdateCategory(Guid id, [FromBody] SaveInventoryCategoryRequest request, CancellationToken ct)
        => OkResponse(await _catalog.UpdateCategoryAsync(id, request, ct), "Inventory category updated successfully.");

    [HttpGet("units")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetUnits(CancellationToken ct)
        => OkResponse(await _catalog.GetUnitsAsync(ct));

    [HttpPost("units")]
    [Permission(Permissions.InventoryItemsManage)]
    public async Task<IActionResult> CreateUnit([FromBody] CreateInventoryUnitRequest request, CancellationToken ct)
        => CreatedResponse(await _catalog.CreateUnitAsync(request, ct), "Unit created successfully.");

    [HttpGet("locations")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetLocations(CancellationToken ct)
        => OkResponse(await _catalog.GetLocationsAsync(ct));

    [HttpGet("stores")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetStores(CancellationToken ct)
        => OkResponse(await _stores.GetAsync(ct));

    [HttpPost("stores")]
    [Permission(Permissions.SettingsInventoryManage)]
    public async Task<IActionResult> CreateStore([FromBody] SaveInventoryStoreRequest request, CancellationToken ct)
        => CreatedResponse(await _stores.CreateAsync(request, ct), "Store created successfully.");

    [HttpPut("stores/{id:guid}")]
    [Permission(Permissions.SettingsInventoryManage)]
    public async Task<IActionResult> UpdateStore(Guid id, [FromBody] SaveInventoryStoreRequest request, CancellationToken ct)
        => OkResponse(await _stores.UpdateAsync(id, request, ct), "Store updated successfully.");

    [HttpPut("stores/branches/{branchId:guid}")]
    [Permission(Permissions.SettingsInventoryManage)]
    public async Task<IActionResult> SetBranchStores(Guid branchId, [FromBody] SetBranchStoresRequest request, CancellationToken ct)
        => OkResponse(await _stores.SetBranchStoresAsync(branchId, request, ct), "Branch stores updated successfully.");

    [HttpGet("items")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetItems([FromQuery] InventoryItemsQuery query, CancellationToken ct)
        => OkResponse(await _catalog.GetItemsAsync(query, ct));

    [HttpGet("items/{id:guid}")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetItem(Guid id, CancellationToken ct)
        => OkResponse(await _catalog.GetItemAsync(id, ct));

    [HttpPost("items")]
    [Permission(Permissions.InventoryItemsManage)]
    public async Task<IActionResult> CreateItem([FromBody] SaveInventoryItemRequest request, CancellationToken ct)
        => CreatedResponse(await _catalog.CreateItemAsync(request, ct), "Inventory item created successfully.");

    [HttpPatch("items/{id:guid}")]
    [Permission(Permissions.InventoryItemsManage)]
    public async Task<IActionResult> UpdateItem(Guid id, [FromBody] SaveInventoryItemRequest request, CancellationToken ct)
        => OkResponse(await _catalog.UpdateItemAsync(id, request, ct), "Inventory item updated successfully.");

    [HttpGet("stock")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetStock([FromQuery] InventoryStockQuery query, CancellationToken ct)
        => OkResponse(await _catalog.GetBalancesAsync(query, ct));

    [HttpPost("stock/opening")]
    [Permission(Permissions.InventoryAdjust)]
    public async Task<IActionResult> PostOpeningStock([FromBody] OpeningStockRequest request, CancellationToken ct)
        => CreatedResponse(await _catalog.PostOpeningStockAsync(request, ct), "Opening stock posted successfully.");

    [HttpGet("stock/alerts")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetStockAlerts(CancellationToken ct)
        => OkResponse(await _catalog.GetLowStockAlertsAsync(ct));

    [HttpGet("adjustments")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetAdjustments([FromQuery] StockAdjustmentsQuery query, CancellationToken ct)
        => PagedOkResponse(await _adjustments.GetAdjustmentsAsync(query, ct));

    [HttpPost("adjustments/waste")]
    [Permission(Permissions.InventoryWaste)]
    public async Task<IActionResult> RecordWaste([FromBody] RecordWasteRequest request, CancellationToken ct)
    {
        var waste = await _adjustments.RecordWasteAsync(request, ct);
        return CreatedResponse(
            waste,
            string.Equals(waste.Status, "PENDING", StringComparison.Ordinal)
                ? "Waste sent for approval."
                : "Waste recorded successfully.");
    }

    [HttpPost("adjustments/count")]
    [Permission(Permissions.InventoryAdjust)]
    public async Task<IActionResult> RecordCountCorrection([FromBody] RecordCountCorrectionRequest request, CancellationToken ct)
    {
        var adjustment = await _adjustments.RecordCountCorrectionAsync(request, ct);
        return CreatedResponse(
            adjustment,
            string.Equals(adjustment.Status, "PENDING", StringComparison.Ordinal)
                ? "Count correction sent for approval."
                : "Count correction posted successfully.");
    }

    [HttpPost("adjustments/stock-count")]
    [Permission(Permissions.InventoryAdjust)]
    public async Task<IActionResult> RecordStockCount([FromBody] RecordStockCountRequest request, CancellationToken ct)
        => CreatedResponse(await _adjustments.RecordStockCountAsync(request, ct), "Stock count recorded successfully.");

    [HttpPost("adjustments/correction")]
    [Permission(Permissions.InventoryAdjust)]
    public async Task<IActionResult> RecordCorrection([FromBody] RecordCorrectionRequest request, CancellationToken ct)
        => CreatedResponse(await _adjustments.RecordCorrectionAsync(request, ct), "Stock correction recorded successfully.");

    [HttpPost("adjustments/{id:guid}/approve")]
    [Permission(Permissions.InventoryApprove)]
    public async Task<IActionResult> ApproveAdjustment(Guid id, CancellationToken ct)
        => OkResponse(await _adjustments.ApproveAsync(id, ct), "Adjustment approved successfully.");

    [HttpPost("adjustments/{id:guid}/reject")]
    [Permission(Permissions.InventoryApprove)]
    public async Task<IActionResult> RejectAdjustment(Guid id, CancellationToken ct)
        => OkResponse(await _adjustments.RejectAsync(id, ct), "Adjustment rejected.");

    [HttpGet("purchases")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetPurchases([FromQuery] PurchasesQuery query, CancellationToken ct)
        => PagedOkResponse(await _stock.GetPurchasesAsync(query, ct));

    [HttpPost("purchases")]
    [Permission(Permissions.InventoryPurchase)]
    public async Task<IActionResult> RecordPurchase([FromBody] RecordPurchaseRequest request, CancellationToken ct)
        => CreatedResponse(await _stock.RecordPurchaseAsync(request, ct), "Purchase recorded successfully.");

    [HttpGet("transfers")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetTransfers([FromQuery] TransfersQuery query, CancellationToken ct)
        => PagedOkResponse(await _stock.GetTransfersAsync(query, ct));

    [HttpPost("transfers")]
    [Permission(Permissions.InventoryTransfer)]
    public async Task<IActionResult> CreateTransfer([FromBody] CreateTransferRequest request, CancellationToken ct)
        => CreatedResponse(await _stock.CreateTransferAsync(request, ct), "Stock transfer posted successfully.");

    [HttpGet("recipes")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetRecipes([FromQuery] RecipesQuery query, CancellationToken ct)
        => OkResponse(await _recipes.GetRecipesAsync(query, ct));

    [HttpGet("recipes/{menuItemId:guid}")]
    [Permission(Permissions.InventoryView)]
    public async Task<IActionResult> GetRecipe(Guid menuItemId, CancellationToken ct)
        => OkResponse(await _recipes.GetRecipeAsync(menuItemId, ct));

    [HttpPut("recipes/{menuItemId:guid}")]
    [Permission(Permissions.InventoryRecipesManage)]
    public async Task<IActionResult> SaveRecipe(Guid menuItemId, [FromBody] SaveRecipeRequest request, CancellationToken ct)
        => OkResponse(await _recipes.SaveRecipeAsync(menuItemId, request, ct), "Recipe saved successfully.");
}

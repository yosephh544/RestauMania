using RestaurantManagement.Implementation.Dtos.Inventory;

namespace RestaurantManagement.Implementation.Interfaces.Inventory;

public interface IInventoryCatalogService
{
    Task<List<InventoryCategoryDto>> GetCategoriesAsync(bool includeInactive, CancellationToken ct = default);
    Task<InventoryCategoryDto> CreateCategoryAsync(SaveInventoryCategoryRequest request, CancellationToken ct = default);
    Task<InventoryCategoryDto> UpdateCategoryAsync(Guid id, SaveInventoryCategoryRequest request, CancellationToken ct = default);

    Task<List<InventoryUnitDto>> GetUnitsAsync(CancellationToken ct = default);
    Task<InventoryUnitDto> CreateUnitAsync(CreateInventoryUnitRequest request, CancellationToken ct = default);

    Task<List<InventoryLocationDto>> GetLocationsAsync(CancellationToken ct = default);

    Task<List<InventoryItemDto>> GetItemsAsync(InventoryItemsQuery query, CancellationToken ct = default);
    Task<InventoryItemDto> GetItemAsync(Guid id, CancellationToken ct = default);
    Task<InventoryItemDto> CreateItemAsync(SaveInventoryItemRequest request, CancellationToken ct = default);
    Task<InventoryItemDto> UpdateItemAsync(Guid id, SaveInventoryItemRequest request, CancellationToken ct = default);

    Task<List<InventoryBalanceDto>> GetBalancesAsync(InventoryStockQuery query, CancellationToken ct = default);
    Task<List<InventoryLowStockAlertDto>> GetLowStockAlertsAsync(CancellationToken ct = default);
    Task<InventoryBalanceDto> PostOpeningStockAsync(OpeningStockRequest request, CancellationToken ct = default);
}

using RestaurantManagement.Implementation.Dtos.Inventory;

namespace RestaurantManagement.Implementation.Interfaces.Inventory;

/// <summary>Owner setup of the restaurant's stores and how each branch uses them.</summary>
public interface IInventoryStoreService
{
    Task<InventoryStoreSetupDto> GetAsync(CancellationToken ct = default);
    Task<InventoryStoreSetupDto> CreateAsync(SaveInventoryStoreRequest request, CancellationToken ct = default);
    Task<InventoryStoreSetupDto> UpdateAsync(Guid id, SaveInventoryStoreRequest request, CancellationToken ct = default);
    Task<InventoryStoreSetupDto> SetBranchStoresAsync(Guid branchId, SetBranchStoresRequest request, CancellationToken ct = default);
}

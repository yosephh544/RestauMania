using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Infrustructure.Common.Responses;

namespace RestaurantManagement.Implementation.Interfaces.Inventory;

public interface IInventoryAdjustmentService
{
    /// <summary>Records spoiled, damaged or lost stock, under the same approval rule as a count.</summary>
    Task<StockAdjustmentDto> RecordWasteAsync(RecordWasteRequest request, CancellationToken ct = default);

    /// <summary>
    /// Records a physical count. Posts immediately when the difference is within the
    /// approval threshold or the actor may approve; otherwise it waits as Pending.
    /// </summary>
    Task<StockAdjustmentDto> RecordCountCorrectionAsync(RecordCountCorrectionRequest request, CancellationToken ct = default);

    /// <summary>
    /// Records a count of several items at once. Every difference follows the same approval
    /// rule on its own; items that match the balance are left alone.
    /// </summary>
    Task<List<StockAdjustmentDto>> RecordStockCountAsync(RecordStockCountRequest request, CancellationToken ct = default);

    /// <summary>Adds or removes a known quantity for a stated reason, under the same approval rule.</summary>
    Task<StockAdjustmentDto> RecordCorrectionAsync(RecordCorrectionRequest request, CancellationToken ct = default);

    Task<PagedResponse<StockAdjustmentDto>> GetAdjustmentsAsync(StockAdjustmentsQuery query, CancellationToken ct = default);

    Task<StockAdjustmentDto> ApproveAsync(Guid id, CancellationToken ct = default);
    Task<StockAdjustmentDto> RejectAsync(Guid id, CancellationToken ct = default);
}

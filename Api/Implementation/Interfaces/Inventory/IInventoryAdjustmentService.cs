using RestaurantManagement.Implementation.Dtos.Inventory;
using RestaurantManagement.Infrustructure.Common.Responses;

namespace RestaurantManagement.Implementation.Interfaces.Inventory;

public interface IInventoryAdjustmentService
{
    /// <summary>Records spoiled, damaged or lost stock; always posted immediately.</summary>
    Task<StockAdjustmentDto> RecordWasteAsync(RecordWasteRequest request, CancellationToken ct = default);

    /// <summary>
    /// Records a physical count. Posts immediately when the difference is within the
    /// approval threshold or the actor may approve; otherwise it waits as Pending.
    /// </summary>
    Task<StockAdjustmentDto> RecordCountCorrectionAsync(RecordCountCorrectionRequest request, CancellationToken ct = default);

    Task<PagedResponse<StockAdjustmentDto>> GetAdjustmentsAsync(StockAdjustmentsQuery query, CancellationToken ct = default);

    Task<StockAdjustmentDto> ApproveAsync(Guid id, CancellationToken ct = default);
    Task<StockAdjustmentDto> RejectAsync(Guid id, CancellationToken ct = default);
}

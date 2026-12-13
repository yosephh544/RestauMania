using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Api.Authorization;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.Orders;
using RestaurantManagement.Implementation.Dtos.QrMenu;
using RestaurantManagement.Implementation.Interfaces.QrMenu;
using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Api.Controllers.QrMenu;

/// <summary>
/// Staff inbox for orders customers placed from the QR menu. Accepting one creates a
/// regular order owned by the accepting staff member, so it flows to the kitchen,
/// bar and cashier like any other order.
/// </summary>
[ApiController]
[Authorize]
[RequireOnlineServicesEnabled]
[Route("api/v1/qr-orders")]
public class QrOrdersController : ApiControllerBase
{
    private readonly IQrMenuService _qrMenuService;

    public QrOrdersController(IQrMenuService qrMenuService)
    {
        _qrMenuService = qrMenuService;
    }

    /// <summary>Pending customer orders for this branch, oldest first; optionally recent handled ones.</summary>
    [HttpGet]
    [Permission(Permissions.OrdersView)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<List<CustomerOrderResponse>>), 200)]
    public async Task<IActionResult> GetInbox([FromQuery] bool includeHandled, CancellationToken ct)
        => OkResponse(await _qrMenuService.GetInboxAsync(includeHandled, ct));

    /// <summary>Confirms a customer order and sends it to the stations as a regular order.</summary>
    [HttpPost("{customerOrderId:guid}/accept")]
    [Permission(Permissions.OrdersCreate)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<OrderResponse>), 200)]
    public async Task<IActionResult> Accept([FromRoute] Guid customerOrderId, CancellationToken ct)
        => OkResponse(await _qrMenuService.AcceptAsync(customerOrderId, ct), "Customer order accepted and sent to the stations.");

    /// <summary>Declines a customer order; the customer sees the reason on their order page.</summary>
    [HttpPost("{customerOrderId:guid}/reject")]
    [Permission(Permissions.OrdersCreate)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<CustomerOrderResponse>), 200)]
    public async Task<IActionResult> Reject(
        [FromRoute] Guid customerOrderId,
        [FromBody] RejectCustomerOrderRequest request,
        CancellationToken ct)
        => OkResponse(await _qrMenuService.RejectAsync(customerOrderId, request, ct), "Customer order declined.");
}

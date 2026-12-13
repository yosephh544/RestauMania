using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.QrMenu;
using RestaurantManagement.Implementation.Interfaces.QrMenu;

namespace RestaurantManagement.Api.Controllers.QrMenu;

/// <summary>
/// Customer QR menu: the page behind each restaurant's public menu link and QR code.
/// Anonymous, but every call answers 404 unless the SuperAdmin enabled the QR menu
/// module for the restaurant.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/v1/public/menu/{slug}")]
public class PublicMenuController : ApiControllerBase
{
    private readonly IQrMenuService _qrMenuService;

    public PublicMenuController(IQrMenuService qrMenuService)
    {
        _qrMenuService = qrMenuService;
    }

    /// <summary>Restaurant branding, branches and the categorized menu for customers.</summary>
    [HttpGet]
    [EnableRateLimiting("public-menu")]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<QrMenuResponse>), 200)]
    public async Task<IActionResult> GetMenu([FromRoute] string slug, CancellationToken ct)
        => OkResponse(await _qrMenuService.GetMenuAsync(slug, ct));

    /// <summary>Sends a customer order to the branch's QR order inbox for staff to confirm.</summary>
    [HttpPost("orders")]
    [EnableRateLimiting("public-orders")]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<CustomerOrderResponse>), 201)]
    public async Task<IActionResult> PlaceOrder(
        [FromRoute] string slug,
        [FromBody] PlaceCustomerOrderRequest request,
        CancellationToken ct)
        => CreatedResponse(await _qrMenuService.PlaceOrderAsync(slug, request, ct),
            "Your order was sent. A staff member will confirm it shortly.");

    /// <summary>Lets the customer follow their order until staff accept or decline it.</summary>
    [HttpGet("orders/{customerOrderId:guid}")]
    [EnableRateLimiting("public-menu")]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<CustomerOrderResponse>), 200)]
    public async Task<IActionResult> GetOrder([FromRoute] string slug, [FromRoute] Guid customerOrderId, CancellationToken ct)
        => OkResponse(await _qrMenuService.GetCustomerOrderAsync(slug, customerOrderId, ct));
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Api.Authorization;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.QrMenu;
using RestaurantManagement.Implementation.Interfaces.QrMenu;
using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Api.Controllers.QrMenu;

/// <summary>
/// Staff list of table bookings customers requested from the public menu. Only
/// available while the SuperAdmin keeps online services enabled for the restaurant.
/// </summary>
[ApiController]
[Authorize]
[RequireOnlineServicesEnabled]
[Route("api/v1/bookings")]
public class BookingsController : ApiControllerBase
{
    private readonly ITableBookingService _bookings;

    public BookingsController(ITableBookingService bookings)
    {
        _bookings = bookings;
    }

    /// <summary>Pending requests plus bookings from <paramref name="from"/> (default: today) onwards.</summary>
    [HttpGet]
    [Permission(Permissions.TablesView)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<List<TableBookingResponse>>), 200)]
    public async Task<IActionResult> GetBookings([FromQuery] DateTime? from, CancellationToken ct)
        => OkResponse(await _bookings.GetBookingsAsync(from, ct));

    [HttpPost("{bookingId:guid}/confirm")]
    [Permission(Permissions.TablesManage)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<TableBookingResponse>), 200)]
    public async Task<IActionResult> Confirm([FromRoute] Guid bookingId, [FromBody] ConfirmTableBookingRequest request, CancellationToken ct)
        => OkResponse(await _bookings.ConfirmAsync(bookingId, request, ct), "Booking confirmed.");

    [HttpPost("{bookingId:guid}/decline")]
    [Permission(Permissions.TablesManage)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<TableBookingResponse>), 200)]
    public async Task<IActionResult> Decline([FromRoute] Guid bookingId, [FromBody] DeclineTableBookingRequest request, CancellationToken ct)
        => OkResponse(await _bookings.DeclineAsync(bookingId, request, ct), "Booking declined.");

    [HttpPost("{bookingId:guid}/cancel")]
    [Permission(Permissions.TablesManage)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<TableBookingResponse>), 200)]
    public async Task<IActionResult> Cancel([FromRoute] Guid bookingId, [FromBody] DeclineTableBookingRequest request, CancellationToken ct)
        => OkResponse(await _bookings.CancelAsync(bookingId, request, ct), "Booking cancelled.");
}

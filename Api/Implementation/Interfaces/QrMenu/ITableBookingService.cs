using RestaurantManagement.Implementation.Dtos.QrMenu;

namespace RestaurantManagement.Implementation.Interfaces.QrMenu;

/// <summary>
/// Table bookings customers request from the public menu, and the staff list that
/// confirms or declines them. Refused unless the SuperAdmin enabled online
/// services (ordering and booking) for the restaurant.
/// </summary>
public interface ITableBookingService
{
    Task<PublicTableBookingResponse> RequestAsync(string slug, RequestTableBookingRequest request, CancellationToken ct = default);
    Task<PublicTableBookingResponse> GetPublicAsync(string slug, Guid bookingId, CancellationToken ct = default);

    Task<List<TableBookingResponse>> GetBookingsAsync(DateTime? from, CancellationToken ct = default);
    Task<TableBookingResponse> ConfirmAsync(Guid bookingId, ConfirmTableBookingRequest request, CancellationToken ct = default);
    Task<TableBookingResponse> DeclineAsync(Guid bookingId, DeclineTableBookingRequest request, CancellationToken ct = default);
    Task<TableBookingResponse> CancelAsync(Guid bookingId, DeclineTableBookingRequest request, CancellationToken ct = default);
}

using RestaurantManagement.Implementation.Dtos.Orders;
using RestaurantManagement.Implementation.Dtos.QrMenu;

namespace RestaurantManagement.Implementation.Interfaces.QrMenu;

/// <summary>
/// Customer QR menu: the public menu and ordering behind a restaurant's menu link,
/// and the staff inbox that turns customer orders into regular orders. The menu is
/// public for every active restaurant; ordering is refused unless the SuperAdmin
/// enabled online ordering for the restaurant.
/// </summary>
public interface IQrMenuService
{
    Task<QrMenuResponse> GetMenuAsync(string slug, CancellationToken ct = default);
    Task<CustomerOrderResponse> PlaceOrderAsync(string slug, PlaceCustomerOrderRequest request, CancellationToken ct = default);
    Task<CustomerOrderResponse> GetCustomerOrderAsync(string slug, Guid customerOrderId, CancellationToken ct = default);

    Task<List<CustomerOrderResponse>> GetInboxAsync(bool includeHandled, CancellationToken ct = default);
    Task<OrderResponse> AcceptAsync(Guid customerOrderId, CancellationToken ct = default);
    Task<CustomerOrderResponse> RejectAsync(Guid customerOrderId, RejectCustomerOrderRequest request, CancellationToken ct = default);
}

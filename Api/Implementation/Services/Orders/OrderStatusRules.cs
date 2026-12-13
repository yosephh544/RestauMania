using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Orders;

namespace RestaurantManagement.Implementation.Services.Orders;

/// <summary>Order-level status rules shared by the waiter flow and the kitchen/bar stations.</summary>
internal static class OrderStatusRules
{
    /// <summary>
    /// The order is READY once every active line is ready or already served, and SERVED
    /// once every line has been delivered. Any line still cooking keeps it PREPARING.
    /// </summary>
    public static void Recalculate(Order order, DateTime? at = null)
    {
        var now = at ?? DateTime.UtcNow;
        var activeItems = order.OrderItems
            .Where(i => i.ItemStatus != OrderItemStatus.Cancelled)
            .ToList();

        if (activeItems.Count == 0)
            return;

        if (activeItems.All(i => i.ItemStatus == OrderItemStatus.Served))
        {
            order.OrderStatus = OrderStatus.Served;
            order.ServedAt ??= now;
            return;
        }

        if (activeItems.All(i => i.ItemStatus is OrderItemStatus.Prepared or OrderItemStatus.Served))
        {
            order.OrderStatus = OrderStatus.Ready;
            order.ReadyAt ??= now;
            return;
        }

        if (activeItems.Any(i => i.ItemStatus is OrderItemStatus.Prepared or OrderItemStatus.Served
                || i.PreparingAt.HasValue))
        {
            order.OrderStatus = OrderStatus.Preparing;
            order.PreparingAt ??= now;
            return;
        }

        order.OrderStatus = OrderStatus.Pending;
    }
}

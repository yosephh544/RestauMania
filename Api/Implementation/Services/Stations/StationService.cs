using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Orders;
using RestaurantManagement.Implementation.Dtos.Stations;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Inventory;
using RestaurantManagement.Implementation.Interfaces.Orders;
using RestaurantManagement.Implementation.Interfaces.Stations;
using RestaurantManagement.Implementation.Services.Orders;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Extensions;
using RestaurantManagement.Infrustructure.Common.Requests;
using RestaurantManagement.Infrustructure.Common.Responses;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Billing;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Orders;

namespace RestaurantManagement.Implementation.Services.Stations;

public class StationService : IStationService
{
    private readonly RestaurantDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly IOrderService _orderService;
    private readonly IOrderInventoryService _inventory;

    public StationService(
        RestaurantDbContext dbContext,
        ICurrentUserService currentUserService,
        IOrderService orderService,
        IOrderInventoryService inventory)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _orderService = orderService;
        _inventory = inventory;
    }

    public async Task<PagedResponse<StationQueueItemResponse>> GetQueueAsync(PreparationStation station, PagedRequest request, CancellationToken ct = default)
    {
        var query = OpenStationTickets(station)
            .Include(o => o.Waiter)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.MenuItem)
            .OrderBy(o => o.CreatedAt); // Oldest first for the station queue

        var paged = await query.ToPagedResponseAsync(request, ct);

        // Queue numbers are global for the station, not per page, so every role sees
        // the same first-come-first-served order.
        var queueOrderIds = await OpenStationTickets(station)
            .OrderBy(o => o.CreatedAt)
            .Select(o => o.Id)
            .ToListAsync(ct);

        var queuePositions = queueOrderIds
            .Select((id, index) => (id, position: index + 1))
            .ToDictionary(x => x.id, x => x.position);

        var queueItems = paged.Data.Select(o =>
        {
            var stationItems = o.OrderItems
                .Where(i => i.PreparationStation == station && i.ItemStatus != OrderItemStatus.Served)
                .ToList();

            return new StationQueueItemResponse
            {
                OrderId = o.Id,
                OrderNumber = o.OrderNumber,
                TableNumber = o.TableNumber,
                OrderType = o.OrderType.ToWire(),
                QueuePosition = queuePositions.GetValueOrDefault(o.Id),
                WaiterName = o.Waiter?.FullName ?? "Unknown",
                Station = station.ToWire(),
                OrderStatus = o.OrderStatus.ToWire(),
                PaymentStatus = o.PaymentStatus.ToWire(),
                StationStatus = ResolveStationStatus(stationItems).ToWire(),
                CreatedAt = o.CreatedAt,
                Items = stationItems.Select(i => new StationOrderItemDto
                {
                    Id = i.Id,
                    MenuItemId = i.MenuItemId,
                    MenuItemName = i.MenuItem?.Name ?? "Item",
                    MenuItemNameAm = i.MenuItem?.NameAm,
                    Quantity = i.Quantity,
                    CustomerNotes = i.CustomerNotes,
                    ItemStatus = i.ItemStatus.ToWire(),
                    IsAddOn = i.IsAddOn
                }).ToList()
            };
        }).ToList();

        return PagedResponse<StationQueueItemResponse>.Ok(queueItems, paged.Pagination);
    }

    public async Task<OrderResponse> UpdateOrderStatusAsync(PreparationStation station, Guid orderId, UpdateStationOrderStatusRequest request, CancellationToken ct = default)
    {
        var order = await LoadUpdatableOrderAsync(orderId, ct);

        var activeItems = order.OrderItems
            .Where(i => i.PreparationStation == station && i.ItemStatus != OrderItemStatus.Cancelled)
            .ToList();

        if (activeItems.Count == 0)
            throw new ConflictException($"This order has no active {StationName(station)} items.");

        var now = DateTime.UtcNow;
        List<OrderItem> startedItems;

        var action = ParseAction(request.Status);

        if (action == StationTicketAction.Preparing)
        {
            if (activeItems.All(i => i.ItemStatus != OrderItemStatus.Active))
                throw new ConflictException($"All {StationName(station)} items on this order are already ready.");

            startedItems = activeItems
                .Where(i => i.ItemStatus == OrderItemStatus.Active && i.PreparingAt is null)
                .ToList();

            foreach (var item in startedItems)
                item.PreparingAt = now;
        }
        else
        {
            // Bulk convenience: finish whatever is still cooking; already ready or
            // served lines are left untouched.
            startedItems = activeItems
                .Where(i => i.ItemStatus == OrderItemStatus.Active && i.PreparingAt is null)
                .ToList();

            foreach (var item in activeItems.Where(i => i.ItemStatus == OrderItemStatus.Active))
            {
                item.ItemStatus = OrderItemStatus.Prepared;
                item.PreparingAt ??= now;
                item.ReadyAt ??= now;
                item.UpdatedAt = now;
            }
        }

        // Inventory owns recipe deduction; staging shares this unit of work so the
        // ticket and its consumption commit (or fail) together.
        var stockWarnings = await _inventory.StageConsumptionAsync(order, startedItems, ct);

        OrderStatusRules.Recalculate(order, now);

        order.UpdatedAt = now;
        await SaveTicketAsync(ct);

        var response = await _orderService.GetOrderByIdAsync(orderId, ct);
        response.StockWarnings = stockWarnings;
        return response;
    }

    public async Task<OrderResponse> UpdateItemStatusAsync(PreparationStation station, Guid orderId, Guid itemId, UpdateStationOrderStatusRequest request, CancellationToken ct = default)
    {
        var order = await LoadUpdatableOrderAsync(orderId, ct);

        var item = order.OrderItems.FirstOrDefault(i => i.Id == itemId)
            ?? throw new NotFoundException("OrderItem", itemId);

        if (item.PreparationStation != station)
            throw new ForbiddenException($"This item is handled by the {StationName(Other(station))}, not the {StationName(station)}.");

        if (item.ItemStatus == OrderItemStatus.Cancelled)
            throw new ConflictException("This item was cancelled and cannot be prepared.");

        if (item.ItemStatus == OrderItemStatus.Served)
            throw new ConflictException("This item has already been served.");

        var now = DateTime.UtcNow;
        var startedNow = item.PreparingAt is null;

        var action = ParseAction(request.Status);

        if (action == StationTicketAction.Preparing)
        {
            item.PreparingAt ??= now;
        }
        else
        {
            item.ItemStatus = OrderItemStatus.Prepared;
            item.PreparingAt ??= now;
            item.ReadyAt ??= now;
        }

        item.UpdatedAt = now;

        List<StockWarningDto> stockWarnings = [];
        if (startedNow)
            stockWarnings = await _inventory.StageConsumptionAsync(order, new[] { item }, ct);

        OrderStatusRules.Recalculate(order, now);
        order.UpdatedAt = now;

        await SaveTicketAsync(ct);

        var response = await _orderService.GetOrderByIdAsync(orderId, ct);
        response.StockWarnings = stockWarnings;
        return response;
    }

    public async Task CancelOrderAsync(PreparationStation station, Guid orderId, CancelOrderRequest request, CancellationToken ct = default)
    {
        var stationUserId = _currentUserService.RequireUserId();

        var order = await _dbContext.Orders
            .Include(o => o.OrderItems)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw new NotFoundException("Order", orderId);

        if (order.OrderStatus == OrderStatus.Served)
            throw new ConflictException("Served orders cannot be cancelled. Process a customer return instead.");

        if (order.OrderStatus == OrderStatus.CancelledByKitchen)
            throw new ConflictException("Order is already cancelled.");

        // READY orders are already plated and may have been paid; only PENDING/PREPARING
        // tickets can be reversed by a station.
        if (order.OrderStatus == OrderStatus.Ready)
            throw new ConflictException(ErrorMessages.OrderCannotBeCancelled);

        // Parse reason code
        var reasonCodeStr = request.ReasonCode.Replace("_", "");
        if (!Enum.TryParse<CancellationReasonCode>(reasonCodeStr, true, out var reasonCode))
            reasonCode = CancellationReasonCode.Other;

        if (order.OrderItems.Any(i => i.ItemStatus == OrderItemStatus.Served))
            throw new ConflictException("Some items on this order were already served; process a customer return instead of cancelling.");

        // Partial cancellation (single item) vs Full order cancellation
        if (request.OrderItemId.HasValue)
        {
            var item = order.OrderItems.FirstOrDefault(i => i.Id == request.OrderItemId.Value)
                ?? throw new NotFoundException("OrderItem", request.OrderItemId.Value);

            if (item.PreparationStation != station)
                throw new ForbiddenException($"This item is handled by the {StationName(Other(station))}, not the {StationName(station)}.");

            if (item.ItemStatus == OrderItemStatus.Cancelled)
                throw new ConflictException("Order item is already cancelled.");

            if (item.ItemStatus == OrderItemStatus.Served)
                throw new ConflictException("Served items cannot be cancelled. Process a customer return instead.");

            // Reverse the cancelled line (and its snapshotted tax) from the bill.
            var (lineSubtotal, lineTax, _) = TaxPricing.Split(
                item.UnitPrice,
                item.Quantity,
                item.TaxRate,
                order.PricesIncludeTax);

            item.ItemStatus = OrderItemStatus.Cancelled;
            item.UpdatedAt = DateTime.UtcNow;

            order.Subtotal = Math.Max(0m, Math.Round(order.Subtotal - lineSubtotal, 2));
            order.TaxTotal = Math.Max(0m, Math.Round(order.TaxTotal - lineTax, 2));
            order.GrandTotal = Math.Max(0m, Math.Round(order.Subtotal + order.TaxTotal + order.TakeawayFee + order.TipAmount, 2));
            order.UpdatedAt = DateTime.UtcNow;

            // The bill was settled before this change, so the cashier must give the
            // cancelled portion back. Flag the payment instead of silently keeping it.
            if (order.PaymentStatus == PaymentStatus.Paid)
                order.PaymentStatus = PaymentStatus.RefundPending;

            var cancellation = new OrderCancellation
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                OrderItemId = request.OrderItemId.Value,
                CancelledById = stationUserId,
                ReasonCode = reasonCode,
                ReasonNote = request.ReasonNote,
                CreatedAt = DateTime.UtcNow
            };
            _dbContext.OrderCancellations.Add(cancellation);

            // If every item is cancelled the order is cancelled outright; otherwise the
            // remaining station keeps its own progress.
            if (order.OrderItems.All(i => i.ItemStatus == OrderItemStatus.Cancelled))
                ApplyFullOrderCancellation(order);
            else
                OrderStatusRules.Recalculate(order, DateTime.UtcNow);
        }
        else
        {
            // A station may only cancel the whole ticket when the other station has
            // nothing active left to prepare.
            var otherStationHasActiveItems = order.OrderItems.Any(i =>
                i.PreparationStation != station && i.ItemStatus != OrderItemStatus.Cancelled);

            if (otherStationHasActiveItems)
                throw new ConflictException(
                    $"This ticket also has {StationName(Other(station))} items. Cancel the {StationName(station)} items individually so the other station can finish.");

            ApplyFullOrderCancellation(order);

            var cancellation = new OrderCancellation
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                OrderItemId = null,
                CancelledById = stationUserId,
                ReasonCode = reasonCode,
                ReasonNote = request.ReasonNote,
                CreatedAt = DateTime.UtcNow
            };
            _dbContext.OrderCancellations.Add(cancellation);
        }

        await CloseSessionIfNoOrdersLeftAsync(order, ct);

        await _dbContext.SaveChangesAsync(ct);
    }

    // A cancelled ticket must not leave its table marked Occupied forever. Only close
    // the session when nothing else is (or was) served on it and no bill exists -
    // otherwise the payment flow still owns the table.
    private async Task CloseSessionIfNoOrdersLeftAsync(Order order, CancellationToken ct)
    {
        if (order.OrderStatus != OrderStatus.CancelledByKitchen || order.DiningSessionId == Guid.Empty)
            return;

        var session = await _dbContext.DiningSessions
            .Include(s => s.Table)
            .Include(s => s.Orders)
            .Include(s => s.Bills)
            .FirstOrDefaultAsync(s => s.Id == order.DiningSessionId, ct);

        if (session == null || session.Status == DiningSessionStatus.Closed || session.Bills.Count > 0)
            return;

        if (session.Orders.Any(o => o.Id != order.Id && o.OrderStatus != OrderStatus.CancelledByKitchen))
            return;

        session.Status = DiningSessionStatus.Closed;
        session.ClosedAt = DateTime.UtcNow;
        if (session.Table is { } table)
            table.Status = TableStatus.Available;
    }

    // Kitchen balances carry a RowVersion: two operators starting tickets that consume
    // the same ingredient can lose the update. Surface it as a reloadable conflict.
    private async Task SaveTicketAsync(CancellationToken ct)
    {
        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Stock or the ticket changed while saving. Reload the ticket and try again.");
        }
    }

    private static OrderStatus ResolveStationStatus(IReadOnlyCollection<OrderItem> stationItems)
    {
        var active = stationItems
            .Where(i => i.ItemStatus != OrderItemStatus.Cancelled && i.ItemStatus != OrderItemStatus.Served)
            .ToList();

        if (active.Count == 0)
            return OrderStatus.Ready;

        if (active.All(i => i.ItemStatus == OrderItemStatus.Prepared))
            return OrderStatus.Ready;

        if (active.Any(i => i.ItemStatus == OrderItemStatus.Prepared || i.PreparingAt.HasValue))
            return OrderStatus.Preparing;

        return OrderStatus.Pending;
    }

    // READY station tickets stay on the board until a waiter collects them. Served lines
    // leave the board; only orders that still have work for this station are shown.
    // Explicit comparisons: EF Core's JSON-based Contains translation is rejected by this SQL Server.
    private IQueryable<Order> OpenStationTickets(PreparationStation station) => _dbContext.Orders
        .AsNoTracking()
        .Where(o => (o.OrderStatus == OrderStatus.Pending
                || o.OrderStatus == OrderStatus.Preparing
                || o.OrderStatus == OrderStatus.Ready)
            && o.OrderItems.Any(i => i.PreparationStation == station
                && i.ItemStatus != OrderItemStatus.Cancelled
                && i.ItemStatus != OrderItemStatus.Served));

    private async Task<Order> LoadUpdatableOrderAsync(Guid orderId, CancellationToken ct)
    {
        var order = await _dbContext.Orders
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw new NotFoundException("Order", orderId);

        if (order.OrderStatus == OrderStatus.CancelledByKitchen)
            throw new ConflictException("Cannot update status of a cancelled order.");

        if (order.OrderStatus == OrderStatus.Served)
            throw new ConflictException("Cannot update status of an already served order.");

        return order;
    }

    private static StationTicketAction ParseAction(string? status) =>
        Enum.TryParse<StationTicketAction>(status, true, out var action) && Enum.IsDefined(action)
            ? action
            : throw new ValidationException("Status", $"Status must be {StationTicketAction.Preparing.ToWire()} or {StationTicketAction.Ready.ToWire()}.");

    private static PreparationStation Other(PreparationStation station)
        => station == PreparationStation.Bar ? PreparationStation.Kitchen : PreparationStation.Bar;

    private static string StationName(PreparationStation station)
        => station == PreparationStation.Bar ? "bar" : "kitchen";

    private static void ApplyFullOrderCancellation(Order order)
    {
        order.OrderStatus = OrderStatus.CancelledByKitchen;
        order.Subtotal = 0m;
        order.TaxTotal = 0m;
        order.TipAmount = 0m;
        order.GrandTotal = 0m;
        order.UpdatedAt = DateTime.UtcNow;

        foreach (var item in order.OrderItems)
        {
            item.ItemStatus = OrderItemStatus.Cancelled;
            item.UpdatedAt = DateTime.UtcNow;
        }

        // Automatic payment retraction: void any active INITIATED payment
        foreach (var payment in order.Payments.Where(p => p.Status == PaymentGatewayStatus.Initiated))
        {
            payment.Status = PaymentGatewayStatus.Retracted;
            payment.UpdatedAt = DateTime.UtcNow;
        }

        // A prepaid ticket that gets cancelled must not keep the customer's money:
        // flag it so the cashier/manager can refund the settlement.
        if (order.PaymentStatus == PaymentStatus.Paid)
        {
            order.PaymentStatus = PaymentStatus.RefundPending;
        }
        else if (order.PaymentStatus == PaymentStatus.PaymentInitiated)
        {
            order.PaymentStatus = PaymentStatus.Retracted;
        }
    }
}

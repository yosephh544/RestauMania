using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Menu;
using RestaurantManagement.Implementation.Dtos.Orders;
using RestaurantManagement.Implementation.Dtos.QrMenu;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Orders;
using RestaurantManagement.Implementation.Interfaces.QrMenu;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Orders;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using RestaurantManagement.Infrustructure.Common.Extensions;

namespace RestaurantManagement.Implementation.Services.QrMenu;

public class QrMenuService : IQrMenuService
{
    private const int InboxHistoryLimit = 50;

    private readonly RestaurantDbContext _dbContext;
    private readonly IOrderService _orderService;
    private readonly ICurrentUserService _currentUserService;

    public QrMenuService(
        RestaurantDbContext dbContext,
        IOrderService orderService,
        ICurrentUserService currentUserService)
    {
        _dbContext = dbContext;
        _orderService = orderService;
        _currentUserService = currentUserService;
    }

    /* ---------------------------- public (customers) ---------------------------- */

    public async Task<QrMenuResponse> GetMenuAsync(string slug, CancellationToken ct = default)
    {
        // The menu itself is public for every active restaurant; only ordering is gated.
        var restaurant = await PublicRestaurantLookup.LoadActiveAsync(_dbContext, slug, ct);

        var branches = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.RestaurantId == restaurant.Id && b.IsActive)
            .OrderByDescending(b => b.Code == MainBranch.Code)
            .ThenBy(b => b.Name)
            .Select(b => new { b.Id, b.Name, b.Code, b.Address })
            .ToListAsync(ct);

        var branchIds = branches.Select(b => b.Id).ToList();
        var fees = await _dbContext.RestaurantSettings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => branchIds.Contains(s.BranchId))
            .Select(s => new { s.BranchId, s.TakeawayFee })
            .ToListAsync(ct);
        var feeByBranch = fees
            .GroupBy(f => f.BranchId)
            .ToDictionary(g => g.Key, g => g.First().TakeawayFee);

        var categories = await _dbContext.MenuCategories
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.RestaurantId == restaurant.Id && c.IsActive)
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name)
            .Select(c => new PublicMenuCategoryResponse
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                DisplayOrder = c.DisplayOrder,
                Type = c.Type,
                Items = c.MenuItems
                    .Where(i => i.RestaurantId == restaurant.Id)
                    .OrderBy(i => i.DisplayOrder)
                    .ThenBy(i => i.Name)
                    .Select(i => new PublicMenuItemResponse
                    {
                        Id = i.Id,
                        Name = i.Name,
                        NameAm = i.NameAm,
                        Description = i.Description,
                        UnitPrice = i.UnitPrice,
                        IsAvailable = i.IsAvailable,
                        ImageUrl = i.ImageUrl,
                        FastingType = i.FastingType,
                        IsFeatured = i.IsFeatured
                    })
                    .ToList()
            })
            .ToListAsync(ct);

        return new QrMenuResponse
        {
            RestaurantName = restaurant.Name,
            Slug = restaurant.Slug,
            Description = restaurant.Description,
            LogoUrl = restaurant.LogoUrl,
            CoverImageUrl = restaurant.CoverImageUrl,
            OnlineServicesEnabled = restaurant.OnlineServicesAllowed,
            Branches = branches.Select(b => new QrMenuBranchResponse
            {
                Id = b.Id,
                Name = b.Name,
                Code = b.Code,
                Address = b.Address,
                TakeawayFee = feeByBranch.GetValueOrDefault(b.Id)
            }).ToList(),
            Categories = categories.Where(c => c.Items.Count > 0).ToList()
        };
    }

    public async Task<CustomerOrderResponse> PlaceOrderAsync(
        string slug,
        PlaceCustomerOrderRequest request,
        CancellationToken ct = default)
    {
        var restaurant = await PublicRestaurantLookup.LoadWithOnlineServicesAsync(_dbContext, slug, ct);

        if (request.Items is null || request.Items.Count == 0)
            throw new ValidationException("Items", "Order must contain at least one item.");

        var branchId = await PublicRestaurantLookup.ResolveBranchAsync(_dbContext, restaurant.Id, request.BranchId, request.BranchCode, ct);

        var orderType = WireFormat.TryParseOrderType(request.OrderType, out var parsed)
            ? parsed
            : throw new ValidationException("OrderType", $"OrderType must be {WireFormat.DineIn} or {WireFormat.Takeaway}.");
        if (orderType == OrderType.Takeout)
            orderType = OrderType.Takeaway;

        var tableNumber = request.TableNumber.TrimToNull();
        if (orderType == OrderType.DineIn && tableNumber is null)
            throw new ValidationException("TableNumber", "Enter your table number so staff can find you.");

        if (orderType == OrderType.DineIn)
            tableNumber = await ResolveTableNumberAsync(branchId, tableNumber!, ct);

        var requestedIds = request.Items.Select(i => i.MenuItemId).Distinct().ToList();
        var menuItems = await _dbContext.MenuItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => m.RestaurantId == restaurant.Id && requestedIds.Contains(m.Id))
            .Select(m => new { m.Id, m.Name, m.UnitPrice, m.IsAvailable })
            .ToDictionaryAsync(m => m.Id, ct);

        var customerOrder = new CustomerOrder
        {
            Id = Guid.NewGuid(),
            BranchId = branchId,
            Code = PublicRestaurantLookup.NewCode("QR"),
            OrderType = orderType,
            TableNumber = orderType == OrderType.DineIn ? tableNumber : null,
            CustomerName = request.CustomerName.TrimToNull(),
            CustomerPhone = request.CustomerPhone.TrimToNull(),
            Notes = request.Notes.TrimToNull(),
            Status = CustomerOrderStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        decimal total = 0;
        foreach (var line in request.Items)
        {
            if (line.Quantity is < 1 or > 50)
                throw new ValidationException("Quantity", "Quantity must be between 1 and 50.");

            if (!menuItems.TryGetValue(line.MenuItemId, out var menuItem))
                throw new NotFoundException("MenuItem", line.MenuItemId);

            if (!menuItem.IsAvailable)
                throw new ConflictException($"'{menuItem.Name}' is no longer available. Remove it and try again.");

            total += menuItem.UnitPrice * line.Quantity;
            customerOrder.Items.Add(new CustomerOrderItem
            {
                Id = Guid.NewGuid(),
                BranchId = branchId,
                CustomerOrderId = customerOrder.Id,
                MenuItemId = menuItem.Id,
                MenuItemName = menuItem.Name,
                UnitPrice = menuItem.UnitPrice,
                Quantity = line.Quantity,
                Notes = line.Notes.TrimToNull()
            });
        }

        customerOrder.EstimatedTotal = Math.Round(total, 2);

        _dbContext.CustomerOrders.Add(customerOrder);
        await _dbContext.SaveChangesAsync(ct);

        return Map(customerOrder);
    }

    public async Task<CustomerOrderResponse> GetCustomerOrderAsync(
        string slug,
        Guid customerOrderId,
        CancellationToken ct = default)
    {
        var restaurant = await PublicRestaurantLookup.LoadWithOnlineServicesAsync(_dbContext, slug, ct);

        var order = await _dbContext.CustomerOrders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == customerOrderId, ct);

        if (order is null || !await PublicRestaurantLookup.BranchBelongsAsync(_dbContext, order.BranchId, restaurant.Id, ct))
            throw new NotFoundException("CustomerOrder", customerOrderId);

        return Map(order);
    }

    /* ------------------------------ staff inbox ------------------------------ */

    public async Task<List<CustomerOrderResponse>> GetInboxAsync(bool includeHandled, CancellationToken ct = default)
    {
        var pending = await _dbContext.CustomerOrders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.Status == CustomerOrderStatus.Pending)
            .OrderBy(o => o.CreatedAt)
            .ToListAsync(ct);

        var result = pending.Select(Map).ToList();
        if (!includeHandled)
            return result;

        var handled = await _dbContext.CustomerOrders
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.Status != CustomerOrderStatus.Pending)
            .OrderByDescending(o => o.HandledAt)
            .Take(InboxHistoryLimit)
            .ToListAsync(ct);

        result.AddRange(handled.Select(Map));
        return result;
    }

    public async Task<OrderResponse> AcceptAsync(Guid customerOrderId, CancellationToken ct = default)
    {
        var userId = _currentUserService.RequireUserId();

        var customerOrder = await LoadPendingAsync(customerOrderId, ct);

        // Claim the request first: Status is a concurrency token, so a second staff
        // member accepting at the same time fails here instead of creating a duplicate.
        customerOrder.Status = CustomerOrderStatus.Accepted;
        customerOrder.HandledByUserId = userId;
        customerOrder.HandledAt = DateTime.UtcNow;
        await SaveClaimAsync(ct);

        OrderResponse order;
        try
        {
            order = await _orderService.CreateOrderAsync(new CreateOrderRequest
            {
                OrderType = customerOrder.OrderType.ToWire(),
                TableNumber = customerOrder.TableNumber,
                CustomerNotes = BuildOrderNotes(customerOrder),
                Items = customerOrder.Items.Select(i => new CreateOrderItemDto
                {
                    MenuItemId = i.MenuItemId,
                    Quantity = i.Quantity,
                    CustomerNotes = i.Notes
                }).ToList()
            }, ct);
        }
        catch
        {
            // Put the request back in the inbox so it can be fixed or rejected.
            _dbContext.ChangeTracker.Clear();
            var reverted = await _dbContext.CustomerOrders.FirstAsync(o => o.Id == customerOrderId, CancellationToken.None);
            reverted.Status = CustomerOrderStatus.Pending;
            reverted.HandledByUserId = null;
            reverted.HandledAt = null;
            await _dbContext.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        customerOrder.OrderId = order.Id;
        await _dbContext.SaveChangesAsync(ct);
        return order;
    }

    public async Task<CustomerOrderResponse> RejectAsync(
        Guid customerOrderId,
        RejectCustomerOrderRequest request,
        CancellationToken ct = default)
    {
        var userId = _currentUserService.RequireUserId();

        var customerOrder = await LoadPendingAsync(customerOrderId, ct);
        customerOrder.Status = CustomerOrderStatus.Rejected;
        customerOrder.RejectionReason = request.Reason.TrimToNull();
        customerOrder.HandledByUserId = userId;
        customerOrder.HandledAt = DateTime.UtcNow;
        await SaveClaimAsync(ct);

        return Map(customerOrder);
    }

    /* -------------------------------- helpers -------------------------------- */

    private async Task<CustomerOrder> LoadPendingAsync(Guid customerOrderId, CancellationToken ct)
    {
        var customerOrder = await _dbContext.CustomerOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == customerOrderId, ct)
            ?? throw new NotFoundException("CustomerOrder", customerOrderId);

        if (customerOrder.Status != CustomerOrderStatus.Pending)
            throw new ConflictException("This customer order was already handled.");

        return customerOrder;
    }

    private async Task SaveClaimAsync(CancellationToken ct)
    {
        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This customer order was already handled.");
        }
    }

    private static string BuildOrderNotes(CustomerOrder order)
    {
        var parts = new List<string> { $"QR order {order.Code}" };
        if (order.CustomerName is not null) parts.Add(order.CustomerName);
        if (order.CustomerPhone is not null) parts.Add(order.CustomerPhone);
        if (order.Notes is not null) parts.Add(order.Notes);
        var notes = string.Join(" · ", parts);
        return notes.Length <= 500 ? notes : notes[..500];
    }


    private static CustomerOrderResponse Map(CustomerOrder order) => new()
    {
        Id = order.Id,
        Code = order.Code,
        Status = order.Status.ToWire(),
        OrderType = order.OrderType.ToWire(),
        TableNumber = order.TableNumber,
        CustomerName = order.CustomerName,
        CustomerPhone = order.CustomerPhone,
        Notes = order.Notes,
        EstimatedTotal = order.EstimatedTotal,
        RejectionReason = order.RejectionReason,
        OrderId = order.OrderId,
        BranchId = order.BranchId,
        CreatedAt = order.CreatedAt,
        HandledAt = order.HandledAt,
        Items = order.Items.Select(i => new CustomerOrderItemResponse
        {
            MenuItemId = i.MenuItemId,
            Name = i.MenuItemName,
            UnitPrice = i.UnitPrice,
            Quantity = i.Quantity,
            Notes = i.Notes
        }).ToList()
    };

    /// <summary>
    /// Anonymous diners pick the table themselves, so once a branch has set up its tables
    /// only one of its active tables is accepted. Branches that have not set up tables
    /// keep the free-text table number.
    /// </summary>
    private async Task<string> ResolveTableNumberAsync(Guid branchId, string tableNumber, CancellationToken ct)
    {
        if (tableNumber.Length > 20)
            throw new ValidationException("TableNumber", "Enter the table number shown on your table.");

        var tables = await _dbContext.RestaurantTables
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.BranchId == branchId && t.IsActive)
            .Select(t => t.Number)
            .ToListAsync(ct);

        if (tables.Count == 0)
            return tableNumber;

        return tables.FirstOrDefault(number => string.Equals(number.Trim(), tableNumber, StringComparison.OrdinalIgnoreCase))
            ?? throw new ValidationException("TableNumber", "That table number is not one of this restaurant's tables. Check the number on your table.");
    }
}

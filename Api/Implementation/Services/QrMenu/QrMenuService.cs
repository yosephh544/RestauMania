using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Menu;
using RestaurantManagement.Implementation.Dtos.Orders;
using RestaurantManagement.Implementation.Dtos.QrMenu;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Orders;
using RestaurantManagement.Implementation.Interfaces.QrMenu;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Orders;
using RestaurantManagement.Infrustructure.Models.Tenancy;

namespace RestaurantManagement.Implementation.Services.QrMenu;

public class QrMenuService : IQrMenuService
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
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
        var restaurant = await LoadEnabledRestaurantAsync(slug, ct);

        var branches = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.RestaurantId == restaurant.Id && b.IsActive)
            .OrderBy(b => b.Name)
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
                        ImageUrl = i.ImageUrl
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
        var restaurant = await LoadEnabledRestaurantAsync(slug, ct);

        if (request.Items is null || request.Items.Count == 0)
            throw new ValidationException("Items", "Order must contain at least one item.");

        var branchId = await ResolveBranchAsync(restaurant.Id, request.BranchId, request.BranchCode, ct);

        var orderType = WireFormat.TryParseOrderType(request.OrderType ?? "DINE_IN", out var parsed)
            ? parsed
            : throw new ValidationException("OrderType", "OrderType must be DINE_IN or TAKEAWAY.");
        if (orderType == OrderType.Takeout)
            orderType = OrderType.Takeaway;

        var tableNumber = Clean(request.TableNumber);
        if (orderType == OrderType.DineIn && tableNumber is null)
            throw new ValidationException("TableNumber", "Enter your table number so staff can find you.");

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
            Code = NewCode(),
            OrderType = orderType,
            TableNumber = orderType == OrderType.DineIn ? tableNumber : null,
            CustomerName = Clean(request.CustomerName),
            CustomerPhone = Clean(request.CustomerPhone),
            Notes = Clean(request.Notes),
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
                Notes = Clean(line.Notes)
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
        var restaurant = await LoadEnabledRestaurantAsync(slug, ct);

        var order = await _dbContext.CustomerOrders
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.Id == customerOrderId &&
                _dbContext.Branches.IgnoreQueryFilters()
                    .Any(b => b.Id == o.BranchId && b.RestaurantId == restaurant.Id))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("CustomerOrder", customerOrderId);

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
        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedException("Staff identity could not be verified from token.");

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
        var userId = _currentUserService.UserId
            ?? throw new UnauthorizedException("Staff identity could not be verified from token.");

        var customerOrder = await LoadPendingAsync(customerOrderId, ct);
        customerOrder.Status = CustomerOrderStatus.Rejected;
        customerOrder.RejectionReason = Clean(request.Reason);
        customerOrder.HandledByUserId = userId;
        customerOrder.HandledAt = DateTime.UtcNow;
        await SaveClaimAsync(ct);

        return Map(customerOrder);
    }

    /* -------------------------------- helpers -------------------------------- */

    /// <summary>
    /// Finds an active restaurant by slug whose QR menu module is enabled. Anything
    /// else is reported as not found so disabled restaurants expose nothing.
    /// </summary>
    private async Task<Restaurant> LoadEnabledRestaurantAsync(string slug, CancellationToken ct)
    {
        var normalized = (slug ?? string.Empty).Trim().ToLowerInvariant();
        var restaurant = normalized.Length == 0
            ? null
            : await _dbContext.Restaurants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Slug == normalized, ct);

        if (restaurant is null || !restaurant.IsActive || !restaurant.QrMenuAllowed)
            throw new NotFoundException("This menu is not available.");

        return restaurant;
    }

    private async Task<Guid> ResolveBranchAsync(Guid restaurantId, Guid? branchId, string? branchCode, CancellationToken ct)
    {
        var branches = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.RestaurantId == restaurantId && b.IsActive)
            .Select(b => new { b.Id, b.Code })
            .ToListAsync(ct);

        if (branchId is { } id)
        {
            return branches.Any(b => b.Id == id)
                ? id
                : throw new ValidationException("BranchId", "Choose a valid branch.");
        }

        var code = Clean(branchCode);
        if (code is not null)
        {
            var match = branches.FirstOrDefault(b => string.Equals(b.Code, code, StringComparison.OrdinalIgnoreCase));
            return match?.Id ?? throw new ValidationException("BranchCode", "Choose a valid branch.");
        }

        return branches.Count switch
        {
            1 => branches[0].Id,
            0 => throw new NotFoundException("This menu is not available."),
            _ => throw new ValidationException("BranchId", "Choose the branch you are ordering from.")
        };
    }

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

    private static string NewCode()
    {
        Span<char> chars = stackalloc char[5];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
        return $"QR-{new string(chars)}";
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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
}

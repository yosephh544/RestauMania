using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.QrMenu;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.QrMenu;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums;
using RestaurantManagement.Infrustructure.Enums.Orders;
using RestaurantManagement.Infrustructure.Models.Orders;

namespace RestaurantManagement.Implementation.Services.QrMenu;

public class TableBookingService : ITableBookingService
{
    /// <summary>How far ahead customers may book.</summary>
    private static readonly TimeSpan MaxLeadTime = TimeSpan.FromDays(90);

    /// <summary>Small allowance for clock drift between the phone and the server.</summary>
    private static readonly TimeSpan PastTolerance = TimeSpan.FromMinutes(5);

    private readonly RestaurantDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly TimeProvider _clock;

    public TableBookingService(
        RestaurantDbContext dbContext,
        ICurrentUserService currentUserService,
        TimeProvider? clock = null)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _clock = clock ?? TimeProvider.System;
    }

    /* ---------------------------- public (customers) ---------------------------- */

    public async Task<PublicTableBookingResponse> RequestAsync(
        string slug,
        RequestTableBookingRequest request,
        CancellationToken ct = default)
    {
        var restaurant = await PublicRestaurantLookup.LoadWithOnlineServicesAsync(_dbContext, slug, ct);
        var branchId = await PublicRestaurantLookup.ResolveBranchAsync(
            _dbContext, restaurant.Id, request.BranchId, request.BranchCode, ct);

        var name = Clean(request.CustomerName)
            ?? throw new ValidationException("CustomerName", "Enter your name.");
        var phone = Clean(request.CustomerPhone)
            ?? throw new ValidationException("CustomerPhone", "Enter a phone number so the restaurant can reach you.");

        if (request.PartySize is < 1 or > 50)
            throw new ValidationException("PartySize", "Party size must be between 1 and 50.");

        var now = _clock.GetUtcNow();
        if (request.ReservedFor < now - PastTolerance)
            throw new ValidationException("ReservedFor", "Choose a time in the future.");
        if (request.ReservedFor > now + MaxLeadTime)
            throw new ValidationException("ReservedFor", "Bookings can be made up to 90 days ahead.");

        var booking = new TableBooking
        {
            Id = Guid.NewGuid(),
            BranchId = branchId,
            Code = PublicRestaurantLookup.NewCode("BK"),
            CustomerName = name,
            CustomerPhone = phone,
            PartySize = request.PartySize,
            ReservedFor = request.ReservedFor.UtcDateTime,
            Notes = Clean(request.Notes),
            Status = TableBookingStatus.Pending,
            CreatedAt = now.UtcDateTime
        };

        _dbContext.TableBookings.Add(booking);
        await _dbContext.SaveChangesAsync(ct);
        return MapPublic(booking);
    }

    public async Task<PublicTableBookingResponse> GetPublicAsync(string slug, Guid bookingId, CancellationToken ct = default)
    {
        var restaurant = await PublicRestaurantLookup.LoadWithOnlineServicesAsync(_dbContext, slug, ct);

        var booking = await _dbContext.TableBookings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct);

        if (booking is null || !await PublicRestaurantLookup.BranchBelongsAsync(_dbContext, booking.BranchId, restaurant.Id, ct))
            throw new NotFoundException("TableBooking", bookingId);

        return MapPublic(booking);
    }

    /* ------------------------------- staff list ------------------------------- */

    public async Task<List<TableBookingResponse>> GetBookingsAsync(DateTime? from, CancellationToken ct = default)
    {
        // Default: everything still pending plus bookings from the start of today (UTC) on.
        var since = (from ?? _clock.GetUtcNow().UtcDateTime.Date).ToUniversalTime();

        var bookings = await _dbContext.TableBookings
            .AsNoTracking()
            .Where(b => b.Status == TableBookingStatus.Pending || b.ReservedFor >= since)
            .OrderBy(b => b.ReservedFor)
            .Take(200)
            .ToListAsync(ct);

        return bookings.Select(Map).ToList();
    }

    public async Task<TableBookingResponse> ConfirmAsync(
        Guid bookingId,
        ConfirmTableBookingRequest request,
        CancellationToken ct = default)
    {
        var booking = await LoadForUpdateAsync(bookingId, ct);
        if (booking.Status != TableBookingStatus.Pending)
            throw new ConflictException("This booking was already handled.");

        booking.Status = TableBookingStatus.Confirmed;
        booking.TableNumber = Clean(request.TableNumber);
        booking.StaffNote = Clean(request.Note);
        Stamp(booking);
        await SaveAsync(ct);
        return Map(booking);
    }

    public async Task<TableBookingResponse> DeclineAsync(
        Guid bookingId,
        DeclineTableBookingRequest request,
        CancellationToken ct = default)
    {
        var booking = await LoadForUpdateAsync(bookingId, ct);
        if (booking.Status != TableBookingStatus.Pending)
            throw new ConflictException("This booking was already handled.");

        booking.Status = TableBookingStatus.Declined;
        booking.StaffNote = Clean(request.Reason);
        Stamp(booking);
        await SaveAsync(ct);
        return Map(booking);
    }

    public async Task<TableBookingResponse> CancelAsync(
        Guid bookingId,
        DeclineTableBookingRequest request,
        CancellationToken ct = default)
    {
        var booking = await LoadForUpdateAsync(bookingId, ct);
        if (booking.Status != TableBookingStatus.Confirmed)
            throw new ConflictException("Only confirmed bookings can be cancelled.");

        booking.Status = TableBookingStatus.Cancelled;
        booking.StaffNote = Clean(request.Reason) ?? booking.StaffNote;
        Stamp(booking);
        await SaveAsync(ct);
        return Map(booking);
    }

    /* -------------------------------- helpers -------------------------------- */

    private async Task<TableBooking> LoadForUpdateAsync(Guid bookingId, CancellationToken ct)
        => await _dbContext.TableBookings.FirstOrDefaultAsync(b => b.Id == bookingId, ct)
            ?? throw new NotFoundException("TableBooking", bookingId);

    private void Stamp(TableBooking booking)
    {
        booking.HandledByUserId = _currentUserService.UserId
            ?? throw new UnauthorizedException("Staff identity could not be verified from token.");
        booking.HandledAt = _clock.GetUtcNow().UtcDateTime;
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This booking was already handled.");
        }
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static PublicTableBookingResponse MapPublic(TableBooking booking) => new()
    {
        Id = booking.Id,
        Code = booking.Code,
        Status = booking.Status.ToWire(),
        PartySize = booking.PartySize,
        ReservedFor = DateTime.SpecifyKind(booking.ReservedFor, DateTimeKind.Utc),
        TableNumber = booking.Status == TableBookingStatus.Confirmed ? booking.TableNumber : null,
        StaffNote = booking.StaffNote
    };

    private static TableBookingResponse Map(TableBooking booking) => new()
    {
        Id = booking.Id,
        Code = booking.Code,
        Status = booking.Status.ToWire(),
        CustomerName = booking.CustomerName,
        CustomerPhone = booking.CustomerPhone,
        PartySize = booking.PartySize,
        ReservedFor = DateTime.SpecifyKind(booking.ReservedFor, DateTimeKind.Utc),
        Notes = booking.Notes,
        TableNumber = booking.TableNumber,
        StaffNote = booking.StaffNote,
        BranchId = booking.BranchId,
        CreatedAt = booking.CreatedAt,
        HandledAt = booking.HandledAt
    };
}

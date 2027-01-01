using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Configuration;
using RestaurantManagement.Implementation.Interfaces.Configuration;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Configuration;

namespace RestaurantManagement.Implementation.Services.Configuration;

public sealed class PlatformPaymentService : IPlatformPaymentService
{
    private readonly RestaurantDbContext _db;

    public PlatformPaymentService(RestaurantDbContext db) => _db = db;

    public async Task<List<PaymentProviderDto>> GetProvidersAsync(CancellationToken ct = default)
    {
        var providers = await _db.PaymentProviderSettings
            .AsNoTracking()
            .OrderBy(p => p.SortOrder)
            .ToListAsync(ct);

        return providers.Select(Map).ToList();
    }

    public async Task<PaymentProviderDto> SetAvailabilityAsync(
        string code,
        bool isAvailable,
        CancellationToken ct = default)
    {
        var normalized = code.Trim().ToUpperInvariant();
        var provider = await _db.PaymentProviderSettings
            .FirstOrDefaultAsync(p => p.Code == normalized, ct)
            ?? throw new NotFoundException("Payment provider", code);

        if (isAvailable && !provider.IsIntegrated)
            throw new ValidationException("IsAvailable", $"{provider.Name} is planned but not integrated yet.");

        provider.IsAvailable = isAvailable;
        provider.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return Map(provider);
    }

    private static PaymentProviderDto Map(PaymentProviderSetting provider) => new()
    {
        Code = provider.Code,
        Name = provider.Name,
        Kind = provider.Kind,
        ProbeUrl = provider.ProbeUrl,
        IsIntegrated = provider.IsIntegrated,
        IsAvailable = provider.IsAvailable,
        SortOrder = provider.SortOrder,
        UpdatedAt = provider.UpdatedAt
    };
}

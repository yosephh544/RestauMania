using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Configuration;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Implementation.Interfaces.Configuration;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Inventory;
using RestaurantManagement.Infrustructure.Models.Tenancy;
using RestaurantManagement.Infrustructure.Common.Extensions;

namespace RestaurantManagement.Implementation.Services.Configuration;

public class SettingsService : ISettingsService
{
    private readonly RestaurantDbContext _dbContext;
    private readonly ICurrentUserService _currentUserService;
    private readonly ITenantContext? _tenantContext;

    public SettingsService(
        RestaurantDbContext dbContext,
        ICurrentUserService currentUserService,
        ITenantContext? tenantContext = null)
    {
        _dbContext = dbContext;
        _currentUserService = currentUserService;
        _tenantContext = tenantContext;
    }

    public async Task<RestaurantSettingsDto> GetAsync(bool includeSensitive = false, CancellationToken ct = default)
    {
        var settings = await _dbContext.RestaurantSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        var branding = await LoadBrandingAsync(ct);
        return Map(settings ?? new RestaurantSettings(), branding, includeSensitive);
    }

    public async Task<RestaurantSettingsDto> UpdateAsync(UpdateRestaurantSettingsRequest request, CancellationToken ct = default)
    {
        if (request.TipPresets.Count > 8 || request.TipPresets.Any(p => p < 0 || p > 100))
            throw new ValidationException("TipPresets", "Provide at most 8 tip presets between 0 and 100.");

        if (!string.IsNullOrWhiteSpace(request.PaymentQr) &&
            (!Uri.TryCreate(request.PaymentQr.Trim(), UriKind.Absolute, out var qrUri) ||
             (qrUri.Scheme != Uri.UriSchemeHttp && qrUri.Scheme != Uri.UriSchemeHttps)))
        {
            throw new ValidationException("PaymentQr", "The payment QR link must be an http(s) URL.");
        }

        var webhookSecret = string.IsNullOrWhiteSpace(request.WebhookSecret)
            ? null
            : request.WebhookSecret.Trim();

        if (webhookSecret is not null && webhookSecret.Length < 16)
            throw new ValidationException("WebhookSecret", "The webhook secret must be at least 16 characters.");

        var settings = await _dbContext.RestaurantSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new RestaurantSettings { Id = Guid.NewGuid() };
            _dbContext.RestaurantSettings.Add(settings);
        }

        var branding = await LoadBrandingAsync(ct, tracked: true);

        // Restaurant branding belongs to the platform console; staff settings may
        // rename only their own branch.
        if (branding.Branch is not null && !string.IsNullOrWhiteSpace(request.Branch))
        {
            var branchName = request.Branch.Trim();
            if (branchName != branding.Branch.Name)
            {
                branding.Branch.Name = branchName;
                branding.Branch.UpdatedAt = DateTime.UtcNow;
            }
        }

        settings.RestaurantName = branding.Restaurant?.Name ?? request.Restaurant.Trim();
        settings.BranchName = branding.Branch?.Name ?? request.Branch.Trim();
        settings.Phone = request.Phone.TrimToNull();
        settings.Address = request.Address.TrimToNull();
        settings.TaxRate = request.TaxRate;
        settings.PricesIncludeTax = request.PricesIncludeTax;
        settings.ServiceCharge = request.ServiceCharge;
        settings.TakeawayFee = request.TakeawayFee;
        settings.TipPresetsCsv = string.Join(',', request.TipPresets.Select(p => p.ToString("0.##")));
        settings.CashEnabled = request.Cash;
        settings.QrEnabled = request.Qr;
        settings.PhonePayEnabled = request.PhonePay;
        // Payout accounts decide where customers' money goes and what receipt verification
        // accepts, so only the Owner (settings.payments.manage) may change them, and every
        // change is recorded.
        var payout = new (string Key, string? Old, string? New, bool Secret)[]
        {
            ("payments.telebirr", settings.TelebirrNumber, request.Telebirr.TrimToNull(), false),
            ("payments.cbe", settings.CbeAccountNumber, request.Cbe.TrimToNull(), false),
            ("payments.account_name", settings.AccountHolderName, request.AccountName.TrimToNull(), false),
            ("payments.qr_url", settings.PaymentQrUrl, request.PaymentQr.TrimToNull(), false),
            ("payments.webhook_secret", settings.WebhookSecret, webhookSecret, true)
        };
        var payoutChanges = payout.Where(c => !string.Equals(c.Old, c.New, StringComparison.Ordinal)).ToList();
        if (payoutChanges.Count > 0)
        {
            var actorIsSuperAdmin = string.Equals(_currentUserService.Role, Roles.SuperAdmin, StringComparison.Ordinal);
            if (!actorIsSuperAdmin && !_currentUserService.HasPermission(Permissions.SettingsPaymentsManage))
                throw new ForbiddenException("Only the Owner can change the payment accounts.");

            var actorId = _currentUserService.RequireUserId();
            var actorName = await _dbContext.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.Id == actorId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(ct) ?? actorId.ToString();

            foreach (var change in payoutChanges)
            {
                _dbContext.InventorySettingAudits.Add(new InventorySettingAudit
                {
                    Id = Guid.NewGuid(),
                    SettingKey = change.Key,
                    OldValue = change.Secret ? (change.Old is null ? null : "(set)") : change.Old,
                    NewValue = change.Secret ? (change.New is null ? null : "(changed)") : change.New,
                    ChangedByUserId = actorId,
                    ChangedByUsername = actorName,
                    ChangedAt = DateTime.UtcNow
                });
            }
        }

        settings.WebhookSecret = webhookSecret;
        settings.TelebirrNumber = request.Telebirr.TrimToNull();
        settings.CbeAccountNumber = request.Cbe.TrimToNull();
        settings.AccountHolderName = request.AccountName.TrimToNull();
        settings.PaymentQrUrl = request.PaymentQr.TrimToNull();
        settings.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);
        return Map(settings, branding, includeSensitive: true);
    }

    public async Task<RestaurantSettingsDto> UpdateInventorySettingsAsync(UpdateInventorySettingsRequest request, CancellationToken ct = default)
    {
        if (request.ApprovalThreshold < 0)
            throw new ValidationException("ApprovalThreshold", "The approval threshold cannot be negative.");

        var actorId = _currentUserService.RequireUserId();

        var branding = await LoadBrandingAsync(ct);
        var settings = await _dbContext.RestaurantSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new RestaurantSettings { Id = Guid.NewGuid() };
            _dbContext.RestaurantSettings.Add(settings);
        }

        var actorName = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == actorId)
            .Select(u => u.Username)
            .FirstOrDefaultAsync(ct) ?? actorId.ToString();

        var now = DateTime.UtcNow;

        void Track(string key, string oldValue, string newValue)
        {
            if (oldValue == newValue) return;

            _dbContext.InventorySettingAudits.Add(new InventorySettingAudit
            {
                Id = Guid.NewGuid(),
                SettingKey = key,
                OldValue = oldValue,
                NewValue = newValue,
                ChangedByUserId = actorId,
                ChangedByUsername = actorName,
                ChangedAt = now
            });
        }

        Track("inventory.blockNegativeStock",
            settings.InventoryBlockNegativeStock.ToString(),
            request.BlockNegativeStock.ToString());
        Track("inventory.adjustmentApprovalThreshold",
            settings.InventoryAdjustmentApprovalThreshold.ToString(CultureInfo.InvariantCulture),
            request.ApprovalThreshold.ToString(CultureInfo.InvariantCulture));

        settings.InventoryBlockNegativeStock = request.BlockNegativeStock;
        settings.InventoryAdjustmentApprovalThreshold = request.ApprovalThreshold;
        settings.UpdatedAt = now;

        await _dbContext.SaveChangesAsync(ct);
        return Map(settings, branding, includeSensitive: true);
    }

    private async Task<RestaurantBranding> LoadBrandingAsync(CancellationToken ct, bool tracked = false)
    {
        Restaurant? restaurant = null;
        Branch? branch = null;

        if (_tenantContext?.RestaurantId is { } restaurantId && restaurantId != Guid.Empty)
        {
            var restaurants = tracked
                ? _dbContext.Restaurants.AsQueryable()
                : _dbContext.Restaurants.AsNoTracking();
            restaurant = await restaurants.FirstOrDefaultAsync(r => r.Id == restaurantId, ct);
        }

        if (_tenantContext?.BranchId is { } branchId && branchId != Guid.Empty)
        {
            var branches = tracked
                ? _dbContext.Branches.AsQueryable()
                : _dbContext.Branches.AsNoTracking();
            branch = await branches.FirstOrDefaultAsync(b => b.Id == branchId, ct);
        }

        return new RestaurantBranding(restaurant, branch);
    }

    private sealed record RestaurantBranding(Restaurant? Restaurant, Branch? Branch);

    private static RestaurantSettingsDto Map(
        RestaurantSettings settings,
        RestaurantBranding branding,
        bool includeSensitive) => new()
    {
        RestaurantId = branding.Restaurant?.Id,
        BranchId = branding.Branch?.Id,
        Restaurant = branding.Restaurant?.Name ?? settings.RestaurantName,
        Branch = branding.Branch?.Name ?? settings.BranchName,
        Slug = branding.Restaurant?.Slug,
        LogoUrl = branding.Restaurant?.LogoUrl,
        CoverImageUrl = branding.Restaurant?.CoverImageUrl,
        Email = branding.Restaurant?.Email,
        Website = branding.Restaurant?.Website,
        City = branding.Branch?.City ?? branding.Restaurant?.City,
        Phone = settings.Phone,
        Address = settings.Address,
        TaxRate = settings.TaxRate,
        PricesIncludeTax = settings.PricesIncludeTax,
        ServiceCharge = settings.ServiceCharge,
        TakeawayFee = settings.TakeawayFee,
        TipPresets = settings.TipPresetsCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(value => decimal.TryParse(value, out var parsed) ? parsed : (decimal?)null)
            .Where(value => value.HasValue)
            .Select(value => value!.Value)
            .ToList(),
        Cash = settings.CashEnabled,
        Qr = settings.QrEnabled,
        PhonePay = settings.PhonePayEnabled,
        WebhookSecret = includeSensitive ? settings.WebhookSecret : null,
        Telebirr = settings.TelebirrNumber,
        Cbe = settings.CbeAccountNumber,
        AccountName = settings.AccountHolderName,
        PaymentQr = settings.PaymentQrUrl,
        InventoryAllowed = branding.Restaurant?.InventoryAllowed ?? true,
        OnlineServicesAllowed = branding.Restaurant?.OnlineServicesAllowed ?? false,
        FinanceAllowed = branding.Restaurant?.FinanceAllowed ?? false,
        InventoryBlockNegativeStock = settings.InventoryBlockNegativeStock,
        InventoryAdjustmentApprovalThreshold = settings.InventoryAdjustmentApprovalThreshold
    };
}

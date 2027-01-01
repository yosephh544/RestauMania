using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Dtos.Common;
using RestaurantManagement.Implementation.Services.Common;
using RestaurantManagement.Implementation.Services.Payment;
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
        var providerAccounts = NormalizeProviderAccounts(request.ProviderAccounts);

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
        settings.UpdatedAt = DateTime.UtcNow;

        // Branch name, phone and address describe one place, so they are never copied.
        var others = await BranchTargets.LoadSettingsAsync(
            _dbContext,
            await BranchTargets.ResolveOthersAsync(_dbContext, _currentUserService, request, Permissions.SettingsManage, ct),
            ct);

        ApplyBilling(settings, request);
        foreach (var other in others.Where(_ => request.ApplyBilling))
            ApplyBilling(other, request);

        // Payout accounts need settings.payments.manage. Without it they stay as they
        // are, and any attempt to change one the actor can see is refused.
        if (_currentUserService.HasPermission(Permissions.SettingsPaymentsManage))
        {
            var paymentTargets = request.ApplyPayments
                ? others.Prepend(settings).ToList()
                : [settings];
            await ApplyPaymentsAsync(paymentTargets, request, providerAccounts, webhookSecret, ct);
        }
        else if (PaymentsDiffer(settings, request, providerAccounts, includeSecret: _currentUserService.HasPermission(Permissions.SettingsView)))
        {
            throw new ForbiddenException("You do not have permission to change the payment accounts.");
        }

        await _dbContext.SaveChangesAsync(ct);
        return Map(settings, branding, includeSensitive: true);
    }

    private static bool PaymentsDiffer(
        RestaurantSettings current,
        UpdateRestaurantSettingsRequest request,
        Dictionary<string, string?>? providerAccounts,
        bool includeSecret) =>
        current.CashEnabled != request.Cash ||
        current.QrEnabled != request.Qr ||
        current.PhonePayEnabled != request.PhonePay ||
        !SameValue(current.TelebirrNumber, request.Telebirr) ||
        !SameValue(current.CbeAccountNumber, request.Cbe) ||
        providerAccounts is not null && !ReadProviderAccounts(current).OrderBy(a => a.Key)
            .SequenceEqual(providerAccounts.OrderBy(a => a.Key)) ||
        !SameValue(current.AccountHolderName, request.AccountName) ||
        !SameValue(current.PaymentQrUrl, request.PaymentQr) ||
        (includeSecret && !SameValue(current.WebhookSecret, request.WebhookSecret));

    private static bool SameValue(string? current, string? requested) =>
        string.Equals(current, requested.TrimToNull(), StringComparison.Ordinal);

    private static void ApplyBilling(RestaurantSettings settings, UpdateRestaurantSettingsRequest request)
    {
        settings.TaxRate = request.TaxRate;
        settings.PricesIncludeTax = request.PricesIncludeTax;
        settings.ServiceCharge = request.ServiceCharge;
        settings.TakeawayFee = request.TakeawayFee;
        settings.TipPresetsCsv = string.Join(',', request.TipPresets.Select(p => p.ToString("0.##")));
        settings.UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Payout accounts decide where customers' money goes and what receipt verification
    /// accepts, so every change is recorded in the branch it affects. The caller has
    /// already checked settings.payments.manage.
    /// </summary>
    private async Task ApplyPaymentsAsync(
        List<RestaurantSettings> targets,
        UpdateRestaurantSettingsRequest request,
        Dictionary<string, string?>? providerAccounts,
        string? webhookSecret,
        CancellationToken ct)
    {
        var changes = targets.SelectMany(settings =>
        {
            var oldAccounts = ReadProviderAccounts(settings);
            var newAccounts = providerAccounts ?? oldAccounts;
            var bankChanges = newAccounts.Keys.Union(oldAccounts.Keys, StringComparer.Ordinal)
                .Select(code => (Settings: settings, Key: $"payments.{code.ToLowerInvariant()}",
                    Old: oldAccounts.GetValueOrDefault(code), New: newAccounts.GetValueOrDefault(code), Secret: false));
            return new (RestaurantSettings Settings, string Key, string? Old, string? New, bool Secret)[]
            {
                (settings, "payments.telebirr", settings.TelebirrNumber, request.Telebirr.TrimToNull(), false),
                (settings, "payments.cbe", settings.CbeAccountNumber, request.Cbe.TrimToNull(), false),
                (settings, "payments.account_name", settings.AccountHolderName, request.AccountName.TrimToNull(), false),
                (settings, "payments.qr_url", settings.PaymentQrUrl, request.PaymentQr.TrimToNull(), false),
                (settings, "payments.webhook_secret", settings.WebhookSecret, webhookSecret, true)
            }.Concat(bankChanges);
        })
            .Where(c => !string.Equals(c.Old, c.New, StringComparison.Ordinal))
            .ToList();

        if (changes.Count > 0)
        {
            var actorId = _currentUserService.RequireUserId();
            var actorName = await _dbContext.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.Id == actorId)
                .Select(u => u.Username)
                .FirstOrDefaultAsync(ct) ?? actorId.ToString();

            foreach (var change in changes)
            {
                _dbContext.InventorySettingAudits.Add(new InventorySettingAudit
                {
                    Id = Guid.NewGuid(),
                    // Empty for a brand-new row of the current branch, which is stamped on save.
                    BranchId = change.Settings.BranchId,
                    SettingKey = change.Key,
                    OldValue = change.Secret ? (change.Old is null ? null : "(set)") : change.Old,
                    NewValue = change.Secret ? (change.New is null ? null : "(changed)") : change.New,
                    ChangedByUserId = actorId,
                    ChangedByUsername = actorName,
                    ChangedAt = DateTime.UtcNow
                });
            }
        }

        foreach (var settings in targets)
        {
            settings.CashEnabled = request.Cash;
            settings.QrEnabled = request.Qr;
            settings.PhonePayEnabled = request.PhonePay;
            settings.WebhookSecret = webhookSecret;
            settings.TelebirrNumber = request.Telebirr.TrimToNull();
            settings.CbeAccountNumber = request.Cbe.TrimToNull();
            if (providerAccounts is not null)
                settings.ProviderAccountsJson = JsonSerializer.Serialize(providerAccounts);
            settings.AccountHolderName = request.AccountName.TrimToNull();
            settings.PaymentQrUrl = request.PaymentQr.TrimToNull();
            settings.UpdatedAt = DateTime.UtcNow;
        }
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

        void Track(Guid branchId, string key, string oldValue, string newValue)
        {
            if (oldValue == newValue) return;

            _dbContext.InventorySettingAudits.Add(new InventorySettingAudit
            {
                Id = Guid.NewGuid(),
                BranchId = branchId,
                SettingKey = key,
                OldValue = oldValue,
                NewValue = newValue,
                ChangedByUserId = actorId,
                ChangedByUsername = actorName,
                ChangedAt = now
            });
        }

        var others = await BranchTargets.ResolveOthersAsync(
            _dbContext, _currentUserService, request, Permissions.SettingsInventoryManage, ct);
        foreach (var target in (await BranchTargets.LoadSettingsAsync(_dbContext, others, ct)).Prepend(settings))
        {
            Track(target.BranchId, "inventory.blockNegativeStock",
                target.InventoryBlockNegativeStock.ToString(),
                request.BlockNegativeStock.ToString());
            Track(target.BranchId, "inventory.adjustmentApprovalThreshold",
                target.InventoryAdjustmentApprovalThreshold.ToString(CultureInfo.InvariantCulture),
                request.ApprovalThreshold.ToString(CultureInfo.InvariantCulture));

            target.InventoryBlockNegativeStock = request.BlockNegativeStock;
            target.InventoryAdjustmentApprovalThreshold = request.ApprovalThreshold;
            target.UpdatedAt = now;
        }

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
        ProviderAccounts = ReadProviderAccounts(settings),
        AccountName = settings.AccountHolderName,
        PaymentQr = settings.PaymentQrUrl,
        InventoryAllowed = branding.Restaurant?.InventoryAllowed ?? true,
        OnlineServicesAllowed = branding.Restaurant?.OnlineServicesAllowed ?? false,
        FinanceAllowed = branding.Restaurant?.FinanceAllowed ?? false,
        InventoryBlockNegativeStock = settings.InventoryBlockNegativeStock,
        InventoryAdjustmentApprovalThreshold = settings.InventoryAdjustmentApprovalThreshold
    };

    private static Dictionary<string, string?>? NormalizeProviderAccounts(Dictionary<string, string?>? accounts)
    {
        if (accounts is null) return null;
        var supported = ChekiBankCodes.PaymentCodes.ToHashSet(StringComparer.Ordinal);
        var normalized = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (key, value) in accounts)
        {
            var code = key.Trim().ToUpperInvariant();
            if (!supported.Contains(code))
                throw new ValidationException("ProviderAccounts", $"'{key}' is not a supported bank or wallet.");
            var account = value.TrimToNull();
            if (account is { Length: > 30 })
                throw new ValidationException("ProviderAccounts", $"{code} account numbers cannot exceed 30 characters.");
            normalized[code] = account;
        }
        return normalized;
    }

    private static Dictionary<string, string?> ReadProviderAccounts(RestaurantSettings settings)
        => string.IsNullOrWhiteSpace(settings.ProviderAccountsJson)
            ? new(StringComparer.Ordinal)
            : JsonSerializer.Deserialize<Dictionary<string, string?>>(settings.ProviderAccountsJson)
                ?? new(StringComparer.Ordinal);
}

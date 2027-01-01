using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Implementation.Services.Inventory;
using RestaurantManagement.Implementation.Dtos.Shifts;
using RestaurantManagement.Implementation.Dtos.Tenancy;
using RestaurantManagement.Implementation.Interfaces.Tenancy;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Exceptions;
using RestaurantManagement.Infrustructure.Common.Extensions;
using RestaurantManagement.Infrustructure.Data;
using RestaurantManagement.Infrustructure.Enums.Identity;
using RestaurantManagement.Infrustructure.Models.Configuration;
using RestaurantManagement.Infrustructure.Models.Tenancy;

namespace RestaurantManagement.Implementation.Services.Tenancy;

public class PlatformService : IPlatformService
{
    private readonly RestaurantDbContext _dbContext;

    public PlatformService(RestaurantDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<RestaurantSummaryDto>> GetRestaurantsAsync(CancellationToken ct = default)
    {
        var restaurants = await _dbContext.Restaurants
            .IgnoreQueryFilters()
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .ToListAsync(ct);

        var branches = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(b => new { b.Id, b.RestaurantId })
            .ToListAsync(ct);

        var branchToRestaurant = branches.ToDictionary(b => b.Id, b => b.RestaurantId);
        var branchCounts = branches
            .GroupBy(b => b.RestaurantId)
            .ToDictionary(g => g.Key, g => g.Count());

        var staff = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.RestaurantId != null)
            .Select(u => new
            {
                RestaurantId = u.RestaurantId!.Value,
                IsOwner = u.RoleEntity != null
                    ? u.RoleEntity.Name == Roles.Owner
                    : u.Role == UserRole.Owner
            })
            .ToListAsync(ct);

        var staffSnapshots = staff
            .GroupBy(s => s.RestaurantId)
            .ToDictionary(
                g => g.Key,
                g => new StaffSnapshot(g.Count(), g.Any(s => s.IsOwner)));

        var menuCounts = await _dbContext.MenuItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .GroupBy(m => m.RestaurantId)
            .Select(g => new { RestaurantId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RestaurantId, x => x.Count, ct);

        var tableBranches = await _dbContext.RestaurantTables
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.IsActive)
            .Select(t => t.BranchId)
            .ToListAsync(ct);

        var tableCounts = tableBranches
            .Where(branchToRestaurant.ContainsKey)
            .Select(id => branchToRestaurant[id])
            .GroupBy(id => id)
            .ToDictionary(g => g.Key, g => g.Count());

        return restaurants.Select(restaurant =>
        {
            var staffCount = staffSnapshots.TryGetValue(restaurant.Id, out var snapshot) ? snapshot.Count : 0;
            var hasOwner = staffSnapshots.TryGetValue(restaurant.Id, out var owners) && owners.HasOwner;
            var branchCount = branchCounts.GetValueOrDefault(restaurant.Id);

            return MapSummary(
                restaurant,
                branchCount,
                staffCount,
                hasOwner,
                menuCounts.GetValueOrDefault(restaurant.Id),
                tableCounts.GetValueOrDefault(restaurant.Id));
        }).ToList();
    }

    public async Task<RestaurantDetailDto> GetRestaurantAsync(Guid restaurantId, CancellationToken ct = default)
    {
        var restaurant = await LoadRestaurantAsync(restaurantId, ct);

        var staffCount = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(u => u.RestaurantId == restaurantId, ct);

        var hasOwner = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(u => u.RestaurantId == restaurantId &&
                (u.RoleEntity != null ? u.RoleEntity.Name == Roles.Owner : u.Role == UserRole.Owner), ct);

        var menuCount = await _dbContext.MenuItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(m => m.RestaurantId == restaurantId, ct);

        var branchIds = restaurant.Branches.Select(b => b.Id).ToList();
        var tableCount = branchIds.Count == 0
            ? 0
            : await _dbContext.RestaurantTables
                .IgnoreQueryFilters()
                .AsNoTracking()
                .CountAsync(t => t.IsActive && branchIds.Contains(t.BranchId), ct);

        return Map(restaurant, staffCount, hasOwner, menuCount, tableCount);
    }

    public async Task<RestaurantDetailDto> CreateRestaurantAsync(CreateRestaurantRequest request, CancellationToken ct = default)
    {
        var name = RequireText(request.Name, "Name");
        var slug = await EnsureUniqueSlugAsync(request.Slug, name, null, ct);

        var now = DateTime.UtcNow;
        var restaurant = new Restaurant
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug,
            Description = request.Description.TrimToNull(),
            Phone = request.Phone.TrimToNull(),
            Email = request.Email.TrimToNull(),
            Website = CleanUrl(request.Website, "Website"),
            Address = request.Address.TrimToNull(),
            City = request.City.TrimToNull(),
            Country = request.Country.TrimToNull(),
            LogoUrl = CleanUrl(request.LogoUrl, "LogoUrl"),
            CoverImageUrl = CleanUrl(request.CoverImageUrl, "CoverImageUrl"),
            IsActive = request.IsActive,
            CreatedAt = now
        };

        _dbContext.Restaurants.Add(restaurant);

        // The registered address becomes the first, main branch so the tenant has a trading
        // location (and per-branch settings row) before an owner is even created.
        var mainBranch = new Branch
        {
            Id = Guid.NewGuid(),
            RestaurantId = restaurant.Id,
            Name = MainBranch.Name,
            Code = MainBranch.Code,
            Phone = restaurant.Phone,
            Address = restaurant.Address,
            City = restaurant.City,
            IsActive = true,
            CreatedAt = now
        };
        _dbContext.Branches.Add(mainBranch);

        _dbContext.RestaurantSettings.Add(new RestaurantSettings
        {
            Id = Guid.NewGuid(),
            BranchId = mainBranch.Id,
            RestaurantName = restaurant.Name,
            BranchName = mainBranch.Name,
            Phone = mainBranch.Phone,
            Address = mainBranch.Address,
            UpdatedAt = now
        });
        await BranchStores.AddForNewBranchAsync(_dbContext, restaurant.Id, mainBranch.Id, "Main Store", ct);

        await _dbContext.SaveChangesAsync(ct);
        return await GetRestaurantAsync(restaurant.Id, ct);
    }

    public async Task<RestaurantDetailDto> UpdateRestaurantAsync(
        Guid restaurantId,
        UpdateRestaurantRequest request,
        CancellationToken ct = default)
    {
        var restaurant = await LoadRestaurantAsync(restaurantId, ct);

        if (request.Name is not null)
            restaurant.Name = RequireText(request.Name, "Name");

        if (request.Slug is not null)
            restaurant.Slug = await EnsureUniqueSlugAsync(request.Slug, restaurant.Name, restaurant.Id, ct);

        if (request.Description is not null) restaurant.Description = request.Description.TrimToNull();
        if (request.Phone is not null) restaurant.Phone = request.Phone.TrimToNull();
        if (request.Email is not null) restaurant.Email = request.Email.TrimToNull();
        if (request.Website is not null) restaurant.Website = CleanUrl(request.Website, "Website");
        if (request.Address is not null) restaurant.Address = request.Address.TrimToNull();
        if (request.City is not null) restaurant.City = request.City.TrimToNull();
        if (request.Country is not null) restaurant.Country = request.Country.TrimToNull();
        if (request.LogoUrl is not null) restaurant.LogoUrl = CleanUrl(request.LogoUrl, "LogoUrl");
        if (request.CoverImageUrl is not null) restaurant.CoverImageUrl = CleanUrl(request.CoverImageUrl, "CoverImageUrl");
        if (request.IsActive.HasValue) restaurant.IsActive = request.IsActive.Value;

        restaurant.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(ct);
        return await GetRestaurantAsync(restaurantId, ct);
    }

    public async Task<RestaurantDetailDto> SetRestaurantStatusAsync(
        Guid restaurantId,
        bool isActive,
        CancellationToken ct = default)
    {
        var restaurant = await LoadRestaurantAsync(restaurantId, ct);
        restaurant.IsActive = isActive;
        restaurant.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(ct);
        return await GetRestaurantAsync(restaurantId, ct);
    }

    public async Task<RestaurantDetailDto> SetRestaurantModulesAsync(
        Guid restaurantId,
        UpdateRestaurantModulesRequest request,
        CancellationToken ct = default)
    {
        var restaurant = await LoadRestaurantAsync(restaurantId, ct);
        restaurant.InventoryAllowed = request.InventoryAllowed;
        if (request.OnlineServicesAllowed is { } onlineServicesAllowed)
            restaurant.OnlineServicesAllowed = onlineServicesAllowed;
        if (request.FinanceAllowed is { } financeAllowed)
            restaurant.FinanceAllowed = financeAllowed;
        restaurant.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);
        return await GetRestaurantAsync(restaurantId, ct);
    }

    public async Task<RestaurantDetailDto> SetBrandImageAsync(
        Guid restaurantId,
        RestaurantBrandImage image,
        string? url,
        CancellationToken ct = default)
    {
        var restaurant = await LoadRestaurantAsync(restaurantId, ct);
        var cleaned = CleanUrl(url, image == RestaurantBrandImage.Logo ? "LogoUrl" : "CoverImageUrl");

        if (image == RestaurantBrandImage.Logo)
            restaurant.LogoUrl = cleaned;
        else
            restaurant.CoverImageUrl = cleaned;

        restaurant.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(ct);
        return await GetRestaurantAsync(restaurantId, ct);
    }

    public async Task<RestaurantPhotoDto> AddPhotoAsync(
        Guid restaurantId,
        CreateRestaurantPhotoRequest request,
        CancellationToken ct = default)
    {
        await EnsureRestaurantExistsAsync(restaurantId, ct);

        var photo = new RestaurantPhoto
        {
            Id = Guid.NewGuid(),
            RestaurantId = restaurantId,
            Url = CleanUrl(request.Url, "Url")
                ?? throw new ValidationException("Url", "Provide a photo URL."),
            Caption = request.Caption.TrimToNull(),
            SortOrder = request.SortOrder,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.RestaurantPhotos.Add(photo);
        await _dbContext.SaveChangesAsync(ct);
        return Map(photo);
    }

    public async Task<string?> RemovePhotoAsync(Guid restaurantId, Guid photoId, CancellationToken ct = default)
    {
        var photo = await _dbContext.RestaurantPhotos
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == photoId && p.RestaurantId == restaurantId, ct)
            ?? throw new NotFoundException("Restaurant photo", photoId);

        var url = photo.Url;
        _dbContext.RestaurantPhotos.Remove(photo);
        await _dbContext.SaveChangesAsync(ct);
        return url;
    }

    public async Task<List<BranchDto>> GetBranchesAsync(Guid restaurantId, CancellationToken ct = default)
    {
        await EnsureRestaurantExistsAsync(restaurantId, ct);

        var branches = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.RestaurantId == restaurantId)
            .OrderByDescending(b => b.Code == MainBranch.Code)
            .ThenBy(b => b.Name)
            .ToListAsync(ct);

        return branches.Select(Map).ToList();
    }

    public async Task<List<ShiftResponse>> GetBranchShiftsAsync(
        Guid restaurantId,
        Guid branchId,
        CancellationToken ct = default)
    {
        await LoadBranchAsync(restaurantId, branchId, ct);

        var shifts = await _dbContext.Shifts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.BranchId == branchId)
            .OrderBy(s => s.StartMinutes)
            .ThenBy(s => s.Name)
            .ToListAsync(ct);

        return shifts
            .Select(s => new ShiftResponse
            {
                Id = s.Id,
                Name = s.Name,
                StartMinutes = s.StartMinutes,
                EndMinutes = s.EndMinutes,
                IsActive = s.IsActive
            })
            .ToList();
    }

    public async Task<BranchDto> CreateBranchAsync(
        Guid restaurantId,
        CreateBranchRequest request,
        CancellationToken ct = default)
    {
        var restaurant = await _dbContext.Restaurants
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.Id == restaurantId)
            .Select(r => new { r.Name, r.InventoryAllowed })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Restaurant", restaurantId);

        var code = await EnsureUniqueCodeAsync(restaurantId, request.Code, null, ct);

        var branch = new Branch
        {
            Id = Guid.NewGuid(),
            RestaurantId = restaurantId,
            Name = RequireText(request.Name, "Name"),
            Code = code,
            Phone = request.Phone.TrimToNull(),
            Address = request.Address.TrimToNull(),
            City = request.City.TrimToNull(),
            MapUrl = CleanUrl(request.MapUrl, "MapUrl"),
            IsActive = request.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Branches.Add(branch);

        // Give every new branch a settings row immediately so per-branch settings,
        // inventory and receipt copy are ready before the branch opens.
        _dbContext.RestaurantSettings.Add(new RestaurantSettings
        {
            Id = Guid.NewGuid(),
            BranchId = branch.Id,
            RestaurantName = restaurant.Name,
            BranchName = branch.Name,
            UpdatedAt = DateTime.UtcNow
        });
        await BranchStores.AddForNewBranchAsync(_dbContext, restaurantId, branch.Id, $"{branch.Name} Store", ct);

        await _dbContext.SaveChangesAsync(ct);
        return Map(branch);
    }

    public async Task<int> CopyBranchSettingsAsync(
        Guid restaurantId,
        Guid sourceBranchId,
        CancellationToken ct = default)
    {
        var branches = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.RestaurantId == restaurantId)
            .ToListAsync(ct);

        var sourceBranch = branches.FirstOrDefault(b => b.Id == sourceBranchId)
            ?? throw new NotFoundException("Branch", sourceBranchId);

        var source = await _dbContext.RestaurantSettings
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.BranchId == sourceBranchId, ct);

        if (source is null)
        {
            var restaurantName = await _dbContext.Restaurants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(r => r.Id == restaurantId)
                .Select(r => r.Name)
                .FirstAsync(ct);

            source = new RestaurantSettings
            {
                RestaurantName = restaurantName,
                BranchName = sourceBranch.Name
            };
        }

        var targets = branches.Where(b => b.Id != sourceBranchId).ToList();
        var targetIds = targets.Select(b => b.Id).ToList();

        var existing = await _dbContext.RestaurantSettings
            .IgnoreQueryFilters()
            .Where(s => targetIds.Contains(s.BranchId))
            .ToDictionaryAsync(s => s.BranchId, ct);

        var now = DateTime.UtcNow;
        foreach (var branch in targets)
        {
            if (!existing.TryGetValue(branch.Id, out var target))
            {
                target = new RestaurantSettings { Id = Guid.NewGuid(), BranchId = branch.Id };
                _dbContext.RestaurantSettings.Add(target);
            }

            target.RestaurantName = source.RestaurantName;
            target.BranchName = branch.Name;
            target.Phone = source.Phone;
            target.Address = source.Address;
            target.TaxRate = source.TaxRate;
            target.PricesIncludeTax = source.PricesIncludeTax;
            target.ServiceCharge = source.ServiceCharge;
            target.TakeawayFee = source.TakeawayFee;
            target.TipPresetsCsv = source.TipPresetsCsv;
            target.CashEnabled = source.CashEnabled;
            target.QrEnabled = source.QrEnabled;
            target.PhonePayEnabled = source.PhonePayEnabled;
            target.WebhookSecret = source.WebhookSecret;
            target.TelebirrNumber = source.TelebirrNumber;
            target.CbeAccountNumber = source.CbeAccountNumber;
            target.ProviderAccountsJson = source.ProviderAccountsJson;
            target.AccountHolderName = source.AccountHolderName;
            target.PaymentQrUrl = source.PaymentQrUrl;
            target.InventoryBlockNegativeStock = source.InventoryBlockNegativeStock;
            target.InventoryAdjustmentApprovalThreshold = source.InventoryAdjustmentApprovalThreshold;
            target.FinanceStockCostMethod = source.FinanceStockCostMethod;
            target.FinanceDeductSalesTax = source.FinanceDeductSalesTax;
            target.UpdatedAt = now;
        }

        await _dbContext.SaveChangesAsync(ct);
        return targets.Count;
    }

    public async Task<BranchDto> UpdateBranchAsync(
        Guid restaurantId,
        Guid branchId,
        UpdateBranchRequest request,
        CancellationToken ct = default)
    {
        var branch = await LoadBranchAsync(restaurantId, branchId, ct);

        if (request.Name is not null)
            branch.Name = RequireText(request.Name, "Name");

        if (request.Code is not null)
            branch.Code = await EnsureUniqueCodeAsync(restaurantId, request.Code, branch.Id, ct);

        if (request.Phone is not null) branch.Phone = request.Phone.TrimToNull();
        if (request.Address is not null) branch.Address = request.Address.TrimToNull();
        if (request.City is not null) branch.City = request.City.TrimToNull();
        if (request.MapUrl is not null) branch.MapUrl = CleanUrl(request.MapUrl, "MapUrl");
        if (request.IsActive.HasValue) branch.IsActive = request.IsActive.Value;

        branch.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(ct);
        return Map(branch);
    }

    public async Task<BranchDto> SetBranchStatusAsync(
        Guid restaurantId,
        Guid branchId,
        bool isActive,
        CancellationToken ct = default)
    {
        var branch = await LoadBranchAsync(restaurantId, branchId, ct);
        branch.IsActive = isActive;
        branch.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(ct);
        return Map(branch);
    }

    private async Task<Restaurant> LoadRestaurantAsync(Guid restaurantId, CancellationToken ct)
    {
        return await _dbContext.Restaurants
            .IgnoreQueryFilters()
            .Include(r => r.Branches)
            .Include(r => r.Photos)
            .FirstOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new NotFoundException("Restaurant", restaurantId);
    }

    private async Task<Branch> LoadBranchAsync(Guid restaurantId, Guid branchId, CancellationToken ct)
    {
        return await _dbContext.Branches
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == branchId && b.RestaurantId == restaurantId, ct)
            ?? throw new NotFoundException("Branch", branchId);
    }

    private async Task EnsureRestaurantExistsAsync(Guid restaurantId, CancellationToken ct)
    {
        if (!await _dbContext.Restaurants.IgnoreQueryFilters().AnyAsync(r => r.Id == restaurantId, ct))
            throw new NotFoundException("Restaurant", restaurantId);
    }

    private async Task<string> EnsureUniqueSlugAsync(
        string? requestedSlug,
        string name,
        Guid? excludeRestaurantId,
        CancellationToken ct)
    {
        var baseSlug = Slugify(string.IsNullOrWhiteSpace(requestedSlug) ? name : requestedSlug);
        var candidate = baseSlug;
        var suffix = 2;

        while (await _dbContext.Restaurants
                   .IgnoreQueryFilters()
                   .AnyAsync(r => r.Slug == candidate && (!excludeRestaurantId.HasValue || r.Id != excludeRestaurantId), ct))
        {
            candidate = $"{baseSlug}-{suffix++}";
        }

        return candidate;
    }

    private async Task<string> EnsureUniqueCodeAsync(
        Guid restaurantId,
        string requestedCode,
        Guid? excludeBranchId,
        CancellationToken ct)
    {
        var code = RequireText(requestedCode, "Code").ToUpperInvariant();

        var exists = await _dbContext.Branches
            .IgnoreQueryFilters()
            .AnyAsync(b => b.RestaurantId == restaurantId && b.Code == code &&
                           (!excludeBranchId.HasValue || b.Id != excludeBranchId), ct);

        if (exists)
            throw new ConflictException("Branch", "Code", code);

        return code;
    }

    private static string RequireText(string? value, string field)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text))
            throw new ValidationException(field, $"{field} is required.");
        return text;
    }

    private static string? CleanUrl(string? value, string field)
    {
        var url = value.TrimToNull();
        if (url is null) return null;

        if (url.StartsWith('/'))
            return url;

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            return url;

        throw new ValidationException(field, "Use an http(s) URL or a site-relative path.");
    }

    private static string Slugify(string value)
    {
        var slug = Regex.Replace(value.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        return slug.Length == 0 ? "restaurant" : slug;
    }

    private sealed record StaffSnapshot(int Count, bool HasOwner);

    private static bool IsProfileComplete(Restaurant restaurant) =>
        !string.IsNullOrWhiteSpace(restaurant.Phone) &&
        !string.IsNullOrWhiteSpace(restaurant.Address) &&
        !string.IsNullOrWhiteSpace(restaurant.City);

    private static int CountOnboarding(
        Restaurant restaurant,
        int branchCount,
        bool hasOwner,
        int menuCount,
        int tableCount)
    {
        var completed = 0;
        if (IsProfileComplete(restaurant)) completed++;
        if (branchCount > 0) completed++;
        if (hasOwner) completed++;
        if (menuCount > 0) completed++;
        if (tableCount > 0) completed++;
        return completed;
    }

    private static RestaurantSummaryDto MapSummary(
        Restaurant restaurant,
        int branchCount,
        int staffCount,
        bool hasOwner,
        int menuCount,
        int tableCount) => new()
    {
        Id = restaurant.Id,
        Name = restaurant.Name,
        Slug = restaurant.Slug,
        LogoUrl = restaurant.LogoUrl,
        CoverImageUrl = restaurant.CoverImageUrl,
        City = restaurant.City,
        Country = restaurant.Country,
        IsActive = restaurant.IsActive,
        InventoryAllowed = restaurant.InventoryAllowed,
        OnlineServicesAllowed = restaurant.OnlineServicesAllowed,
        FinanceAllowed = restaurant.FinanceAllowed,
        BranchCount = branchCount,
        StaffCount = staffCount,
        HasOwner = hasOwner,
        MenuItemCount = menuCount,
        TableCount = tableCount,
        OnboardingCompleted = CountOnboarding(restaurant, branchCount, hasOwner, menuCount, tableCount),
        OnboardingTotal = 5,
        CreatedAt = restaurant.CreatedAt
    };

    private static RestaurantDetailDto Map(
        Restaurant restaurant,
        int staffCount,
        bool hasOwner,
        int menuCount,
        int tableCount) => new()
    {
        Id = restaurant.Id,
        Name = restaurant.Name,
        Slug = restaurant.Slug,
        Description = restaurant.Description,
        Phone = restaurant.Phone,
        Email = restaurant.Email,
        Website = restaurant.Website,
        Address = restaurant.Address,
        City = restaurant.City,
        Country = restaurant.Country,
        LogoUrl = restaurant.LogoUrl,
        CoverImageUrl = restaurant.CoverImageUrl,
        IsActive = restaurant.IsActive,
        InventoryAllowed = restaurant.InventoryAllowed,
        OnlineServicesAllowed = restaurant.OnlineServicesAllowed,
        FinanceAllowed = restaurant.FinanceAllowed,
        CreatedAt = restaurant.CreatedAt,
        UpdatedAt = restaurant.UpdatedAt,
        BranchCount = restaurant.Branches.Count,
        StaffCount = staffCount,
        HasOwner = hasOwner,
        MenuItemCount = menuCount,
        TableCount = tableCount,
        OnboardingCompleted = CountOnboarding(restaurant, restaurant.Branches.Count, hasOwner, menuCount, tableCount),
        OnboardingTotal = 5,
        Onboarding = new OnboardingDto
        {
            ProfileComplete = IsProfileComplete(restaurant),
            HasBranch = restaurant.Branches.Count > 0,
            HasOwner = hasOwner,
            HasMenu = menuCount > 0,
            HasTables = tableCount > 0,
            Completed = CountOnboarding(restaurant, restaurant.Branches.Count, hasOwner, menuCount, tableCount),
            Total = 5
        },
        Branches = restaurant.Branches
            .OrderByDescending(b => b.Code == MainBranch.Code)
            .ThenBy(b => b.Name)
            .Select(Map)
            .ToList(),
        Photos = restaurant.Photos
            .OrderBy(p => p.SortOrder)
            .ThenBy(p => p.CreatedAt)
            .Select(Map)
            .ToList()
    };

    private static BranchDto Map(Branch branch) => new()
    {
        Id = branch.Id,
        RestaurantId = branch.RestaurantId,
        Name = branch.Name,
        Code = branch.Code,
        Phone = branch.Phone,
        Address = branch.Address,
        City = branch.City,
        MapUrl = branch.MapUrl,
        IsActive = branch.IsActive,
        CreatedAt = branch.CreatedAt,
        UpdatedAt = branch.UpdatedAt
    };

    private static RestaurantPhotoDto Map(RestaurantPhoto photo) => new()
    {
        Id = photo.Id,
        RestaurantId = photo.RestaurantId,
        Url = photo.Url,
        Caption = photo.Caption,
        SortOrder = photo.SortOrder,
        CreatedAt = photo.CreatedAt
    };
}

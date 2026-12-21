using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using RestaurantManagement.Implementation.Interfaces.Common;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Implementation.Services.Common;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly RestaurantDbContext _dbContext;
    private HashSet<string>? _permissions;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor, RestaurantDbContext dbContext)
    {
        _httpContextAccessor = httpContextAccessor;
        _dbContext = dbContext;
    }

    public Guid? UserId
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            var claim = user?.FindFirst(ClaimTypes.NameIdentifier) ?? user?.FindFirst("userId");
            if (claim != null && Guid.TryParse(claim.Value, out var guid))
            {
                return guid;
            }
            return null;
        }
    }

    public string? Role
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            return user?.FindFirst(ClaimTypes.Role)?.Value ?? user?.FindFirst("role")?.Value;
        }
    }

    public string? Phone
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            return user?.FindFirst(ClaimTypes.MobilePhone)?.Value;
        }
    }

    public bool IsAuthenticated => _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated ?? false;

    /// <summary>
    /// Reads the user's current permissions from the database, not the token's claims, so a
    /// permission an Owner removes stops working on the next request instead of after the token expires.
    /// </summary>
    public bool HasPermission(string permission)
    {
        if (UserId is not { } userId)
            return false;

        _permissions ??= EffectivePermissions.ForUser(_dbContext, userId);
        return _permissions.Contains(permission);
    }
}

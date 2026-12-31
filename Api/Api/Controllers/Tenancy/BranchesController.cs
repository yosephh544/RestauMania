using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.Tenancy;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Tenancy;
using RestaurantManagement.Infrustructure.Data;

namespace RestaurantManagement.Api.Controllers.Tenancy;

/// <summary>Branches of the signed-in user's restaurant, used by the owner branch switcher.</summary>
[ApiController]
[Authorize]
[Route("api/v1/branches")]
public class BranchesController : ApiControllerBase
{
    private readonly RestaurantDbContext _dbContext;
    private readonly ITenantContext _tenant;

    public BranchesController(RestaurantDbContext dbContext, ITenantContext tenant)
    {
        _dbContext = dbContext;
        _tenant = tenant;
    }

    [HttpGet]
    public async Task<IActionResult> GetBranches(CancellationToken ct)
    {
        if (!_tenant.HasTenant)
            return OkResponse(Array.Empty<BranchDto>());

        var branches = await _dbContext.Branches
            .AsNoTracking()
            .Where(b => b.IsActive)
            .OrderByDescending(b => b.Code == MainBranch.Code)
            .ThenBy(b => b.Name)
            .Select(b => new BranchDto
            {
                Id = b.Id,
                RestaurantId = b.RestaurantId,
                Name = b.Name,
                Code = b.Code,
                Phone = b.Phone,
                Address = b.Address,
                City = b.City,
                MapUrl = b.MapUrl,
                IsActive = b.IsActive,
                CreatedAt = b.CreatedAt,
                UpdatedAt = b.UpdatedAt
            })
            .ToListAsync(ct);

        return OkResponse(branches);
    }
}

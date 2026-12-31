using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.Tenancy;
using RestaurantManagement.Implementation.Interfaces.Tenancy;
using RestaurantManagement.Infrustructure.Common.Constants;

namespace RestaurantManagement.Api.Controllers.Platform;

[ApiController]
[Authorize(Roles = Roles.SuperAdmin)]
[Route("api/v1/platform/restaurants")]
public class PlatformRestaurantsController : ApiControllerBase
{
    private const string ImageFolder = "uploads/platform/restaurants";
    private const string ImageUrlPrefix = "/uploads/platform/restaurants/";

    private readonly IPlatformService _platformService;
    private readonly IWebHostEnvironment _environment;

    public PlatformRestaurantsController(IPlatformService platformService, IWebHostEnvironment environment)
    {
        _platformService = platformService;
        _environment = environment;
    }

    /// <summary>Lists every restaurant on the platform with its branch count.</summary>
    [HttpGet]
    public async Task<IActionResult> GetRestaurants(CancellationToken ct)
        => OkResponse(await _platformService.GetRestaurantsAsync(ct));

    /// <summary>Returns one restaurant with its branches, gallery photos and branding.</summary>
    [HttpGet("{restaurantId:guid}")]
    public async Task<IActionResult> GetRestaurant([FromRoute] Guid restaurantId, CancellationToken ct)
        => OkResponse(await _platformService.GetRestaurantAsync(restaurantId, ct));

    /// <summary>Creates a restaurant tenant. A unique slug is generated when omitted.</summary>
    [HttpPost]
    public async Task<IActionResult> CreateRestaurant([FromBody] CreateRestaurantRequest request, CancellationToken ct)
        => CreatedResponse(await _platformService.CreateRestaurantAsync(request, ct), "Restaurant created successfully.");

    /// <summary>Updates brand identity, contact details, logo, cover image and locations.</summary>
    [HttpPut("{restaurantId:guid}")]
    public async Task<IActionResult> UpdateRestaurant(
        [FromRoute] Guid restaurantId,
        [FromBody] UpdateRestaurantRequest request,
        CancellationToken ct)
        => OkResponse(await _platformService.UpdateRestaurantAsync(restaurantId, request, ct), "Restaurant updated successfully.");

    /// <summary>Activates or suspends an entire restaurant; suspended tenants cannot sign in.</summary>
    [HttpPatch("{restaurantId:guid}/status")]
    public async Task<IActionResult> SetRestaurantStatus(
        [FromRoute] Guid restaurantId,
        [FromBody] SetActiveRequest request,
        CancellationToken ct)
        => OkResponse(await _platformService.SetRestaurantStatusAsync(restaurantId, request.IsActive, ct),
            request.IsActive ? "Restaurant activated." : "Restaurant suspended.");

    /// <summary>Enables or withdraws restaurant-wide modules such as inventory and the customer QR menu.</summary>
    [HttpPatch("{restaurantId:guid}/modules")]
    public async Task<IActionResult> SetModules(
        [FromRoute] Guid restaurantId,
        [FromBody] UpdateRestaurantModulesRequest request,
        CancellationToken ct)
        => OkResponse(await _platformService.SetRestaurantModulesAsync(restaurantId, request, ct),
            request.OnlineServicesAllowed is null && request.FinanceAllowed is null
                ? request.InventoryAllowed
                    ? "Inventory module is now available to this restaurant."
                    : "Inventory module withdrawn from this restaurant."
                : "Restaurant modules updated.");

    /// <summary>Adds a gallery photo link to the restaurant profile.</summary>
    [HttpPost("{restaurantId:guid}/photos")]
    public async Task<IActionResult> AddPhoto(
        [FromRoute] Guid restaurantId,
        [FromBody] CreateRestaurantPhotoRequest request,
        CancellationToken ct)
        => CreatedResponse(await _platformService.AddPhotoAsync(restaurantId, request, ct), "Photo added successfully.");

    /// <summary>Uploads a gallery photo and adds it to the restaurant profile.</summary>
    [HttpPost("{restaurantId:guid}/photos/upload")]
    [RequestSizeLimit(ImageUploadStorage.MaxImageBytes)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadPhoto(
        [FromRoute] Guid restaurantId,
        IFormFile? file,
        [FromForm] string? caption,
        [FromForm] int sortOrder,
        CancellationToken ct)
    {
        await _platformService.GetRestaurantAsync(restaurantId, ct);
        var url = await ImageUploadStorage.SaveAsync(
            file, _environment, ImageFolder, ImageUrlPrefix, $"photo-{restaurantId:N}", ct);

        try
        {
            var photo = await _platformService.AddPhotoAsync(restaurantId, new CreateRestaurantPhotoRequest
            {
                Url = url,
                Caption = caption,
                SortOrder = sortOrder
            }, ct);
            return CreatedResponse(photo, "Photo uploaded successfully.");
        }
        catch
        {
            ImageUploadStorage.Delete(_environment, url, ImageUrlPrefix, ImageFolder, $"photo-{restaurantId:N}");
            throw;
        }
    }

    /// <summary>Removes a gallery photo from the restaurant profile.</summary>
    [HttpDelete("{restaurantId:guid}/photos/{photoId:guid}")]
    public async Task<IActionResult> RemovePhoto(
        [FromRoute] Guid restaurantId,
        [FromRoute] Guid photoId,
        CancellationToken ct)
    {
        var url = await _platformService.RemovePhotoAsync(restaurantId, photoId, ct);
        ImageUploadStorage.Delete(_environment, url, ImageUrlPrefix, ImageFolder, $"photo-{restaurantId:N}");
        return NoContentResponse("Photo removed successfully.");
    }

    /// <summary>Uploads and replaces the restaurant logo.</summary>
    [HttpPost("{restaurantId:guid}/logo")]
    [RequestSizeLimit(ImageUploadStorage.MaxImageBytes)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadLogo(
        [FromRoute] Guid restaurantId,
        IFormFile? file,
        CancellationToken ct)
    {
        var before = await _platformService.GetRestaurantAsync(restaurantId, ct);
        var url = await ImageUploadStorage.SaveAsync(
            file, _environment, ImageFolder, ImageUrlPrefix, $"logo-{restaurantId:N}", ct);
        var updated = await _platformService.SetBrandImageAsync(restaurantId, RestaurantBrandImage.Logo, url, ct);
        ImageUploadStorage.Delete(_environment, before.LogoUrl, ImageUrlPrefix, ImageFolder, $"logo-{restaurantId:N}");
        return OkResponse(updated, "Logo uploaded successfully.");
    }

    /// <summary>Removes the restaurant logo.</summary>
    [HttpDelete("{restaurantId:guid}/logo")]
    public async Task<IActionResult> DeleteLogo([FromRoute] Guid restaurantId, CancellationToken ct)
    {
        var before = await _platformService.GetRestaurantAsync(restaurantId, ct);
        var updated = await _platformService.SetBrandImageAsync(restaurantId, RestaurantBrandImage.Logo, null, ct);
        ImageUploadStorage.Delete(_environment, before.LogoUrl, ImageUrlPrefix, ImageFolder, $"logo-{restaurantId:N}");
        return OkResponse(updated, "Logo removed successfully.");
    }

    /// <summary>Uploads and replaces the restaurant cover image.</summary>
    [HttpPost("{restaurantId:guid}/cover")]
    [RequestSizeLimit(ImageUploadStorage.MaxImageBytes)]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadCover(
        [FromRoute] Guid restaurantId,
        IFormFile? file,
        CancellationToken ct)
    {
        var before = await _platformService.GetRestaurantAsync(restaurantId, ct);
        var url = await ImageUploadStorage.SaveAsync(
            file, _environment, ImageFolder, ImageUrlPrefix, $"cover-{restaurantId:N}", ct);
        var updated = await _platformService.SetBrandImageAsync(restaurantId, RestaurantBrandImage.Cover, url, ct);
        ImageUploadStorage.Delete(_environment, before.CoverImageUrl, ImageUrlPrefix, ImageFolder, $"cover-{restaurantId:N}");
        return OkResponse(updated, "Cover image uploaded successfully.");
    }

    /// <summary>Removes the restaurant cover image.</summary>
    [HttpDelete("{restaurantId:guid}/cover")]
    public async Task<IActionResult> DeleteCover([FromRoute] Guid restaurantId, CancellationToken ct)
    {
        var before = await _platformService.GetRestaurantAsync(restaurantId, ct);
        var updated = await _platformService.SetBrandImageAsync(restaurantId, RestaurantBrandImage.Cover, null, ct);
        ImageUploadStorage.Delete(_environment, before.CoverImageUrl, ImageUrlPrefix, ImageFolder, $"cover-{restaurantId:N}");
        return OkResponse(updated, "Cover image removed successfully.");
    }
}

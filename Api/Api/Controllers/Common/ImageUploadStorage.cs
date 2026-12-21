using RestaurantManagement.Infrustructure.Common.Exceptions;

namespace RestaurantManagement.Api.Controllers.Common;

/// <summary>Validates and stores uploaded images under wwwroot, returning a site-relative URL.</summary>
internal static class ImageUploadStorage
{
    public const long MaxImageBytes = 5 * 1024 * 1024;

    private static readonly Dictionary<string, string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/gif"] = ".gif"
    };

    public static async Task<string> SaveAsync(
        IFormFile? file,
        IWebHostEnvironment environment,
        string folder,
        string urlPrefix,
        string fileNamePrefix,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            throw new ValidationException("file", "Choose an image file to upload.");

        if (file.Length > MaxImageBytes)
            throw new ValidationException("file", "Image must be 5 MB or smaller.");

        if (!AllowedImageTypes.TryGetValue(file.ContentType ?? string.Empty, out var extension))
            throw new ValidationException("file", "Use a JPG, PNG, WEBP or GIF image.");

        if (!await HasValidSignatureAsync(file, extension, ct))
            throw new ValidationException("file", "The file content does not match a supported image type.");

        var directory = Path.Combine(WebRootPath(environment), folder);
        Directory.CreateDirectory(directory);
        var fileName = $"{fileNamePrefix}-{Guid.NewGuid():N}{extension}";
        await using (var stream = File.Create(Path.Combine(directory, fileName)))
            await file.CopyToAsync(stream, ct);

        return $"{urlPrefix}{fileName}";
    }

    /// <param name="ownerPrefix">The file-name prefix the owning record's uploads were saved with
    /// (e.g. the item id). Files without it are never deleted, so a record cannot be pointed at
    /// someone else's upload to remove it.</param>
    public static void Delete(IWebHostEnvironment environment, string? imageUrl, string urlPrefix, string folder, string ownerPrefix)
    {
        if (string.IsNullOrWhiteSpace(imageUrl) ||
            !imageUrl.StartsWith(urlPrefix, StringComparison.OrdinalIgnoreCase))
            return;

        var fileName = Path.GetFileName(imageUrl);
        if (string.IsNullOrWhiteSpace(fileName)) return;
        if (!fileName.StartsWith(ownerPrefix + "-", StringComparison.OrdinalIgnoreCase)) return;

        var path = Path.Combine(WebRootPath(environment), folder, fileName);
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (IOException)
        {
            // A stale file must never block the database update.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string WebRootPath(IWebHostEnvironment environment) =>
        environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");

    private static async Task<bool> HasValidSignatureAsync(IFormFile file, string extension, CancellationToken ct)
    {
        var buffer = new byte[12];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
        if (read < 4)
            return false;

        return extension switch
        {
            ".jpg" => buffer[0] == 0xFF && buffer[1] == 0xD8 && buffer[2] == 0xFF,
            ".png" => buffer[0] == 0x89 && buffer[1] == 0x50 && buffer[2] == 0x4E && buffer[3] == 0x47,
            ".gif" => buffer[0] == 'G' && buffer[1] == 'I' && buffer[2] == 'F' && buffer[3] == '8',
            ".webp" => read >= 12 &&
                       buffer[0] == 'R' && buffer[1] == 'I' && buffer[2] == 'F' && buffer[3] == 'F' &&
                       buffer[8] == 'W' && buffer[9] == 'E' && buffer[10] == 'B' && buffer[11] == 'P',
            _ => false
        };
    }
}

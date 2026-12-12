using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using ShopAPI.Models;

namespace ShopAPI.Services;

public sealed record StoredProductImage(string RelativePath, string PhysicalPath);

public sealed class ProductImageStorage
{
    private static readonly HashSet<string> WritableExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png" };

    private readonly ILogger<ProductImageStorage> _logger;
    private readonly FileExtensionContentTypeProvider _contentTypes = new();

    public ProductImageStorage(
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<ProductImageStorage> logger)
    {
        _logger = logger;

        var webRoot = string.IsNullOrWhiteSpace(environment.WebRootPath)
            ? Path.Combine(environment.ContentRootPath, "wwwroot")
            : environment.WebRootPath;

        LegacyRootPath = Path.GetFullPath(Path.Combine(webRoot, "images"));
        CatalogRootPath = Path.GetFullPath(Path.Combine(webRoot, "catalog"));

        var configuredStoragePath = configuration["ProductImages:StoragePath"];
        RootPath = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredStoragePath)
            ? LegacyRootPath
            : configuredStoragePath);

        Directory.CreateDirectory(RootPath);
        CopyLegacyImages();

        if (environment.IsProduction() &&
            string.IsNullOrWhiteSpace(configuredStoragePath))
        {
            _logger.LogWarning(
                "Product image uploads use wwwroot/images. Configure ProductImages:StoragePath to a persistent mounted volume to retain uploads across deployments.");
        }
    }

    public string RootPath { get; }
    public string LegacyRootPath { get; }
    public string CatalogRootPath { get; }

    public async Task<StoredProductImage> SaveAsync(
        IFormFile image,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (image.Length <= 0)
        {
            throw new InvalidDataException("The product image is empty.");
        }

        var extension = Path.GetExtension(image.FileName);
        if (!WritableExtensions.Contains(extension) ||
            !_contentTypes.TryGetContentType("product" + extension, out var contentType) ||
            !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                "Product images must be JPG, JPEG, or PNG files.");
        }

        var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var physicalPath = Path.Combine(RootPath, fileName);

        await using var stream = new FileStream(
            physicalPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None);
        await image.CopyToAsync(stream, cancellationToken);

        return new StoredProductImage(
            $"images/{fileName}",
            physicalPath);
    }

    public bool TryGetStoredImageFileName(
        string? imagePath,
        out string fileName)
    {
        fileName = string.Empty;
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return false;
        }

        var path = GetPathPart(imagePath);
        var segments = path.Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 2 ||
            !segments[0].Equals("images", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var candidate = Uri.UnescapeDataString(segments[1]);
        var extension = Path.GetExtension(candidate);
        if (!Path.GetFileName(candidate).Equals(candidate, StringComparison.Ordinal) ||
            !WritableExtensions.Contains(extension))
        {
            return false;
        }

        fileName = candidate;
        return true;
    }

    public bool StoredImageExists(string fileName) =>
        Path.GetFileName(fileName).Equals(fileName, StringComparison.Ordinal) &&
        WritableExtensions.Contains(Path.GetExtension(fileName)) &&
        File.Exists(Path.Combine(RootPath, fileName));

    public bool TryGetCatalogImageFileName(
        string? imagePath,
        out int catalogId,
        out string extension)
    {
        catalogId = 0;
        extension = string.Empty;
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return false;
        }

        var path = GetPathPart(imagePath).Replace('\\', '/');
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 2 ||
            !segments[0].Equals("catalog", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var fileName = Uri.UnescapeDataString(segments[1]);
        extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!int.TryParse(Path.GetFileNameWithoutExtension(fileName), out catalogId) ||
            catalogId is < 1 or > 9999 ||
            extension is not (".jpg" or ".jpeg" or ".png" or ".svg"))
        {
            catalogId = 0;
            extension = string.Empty;
            return false;
        }

        return true;
    }

    public bool HasVerifiedCatalogPhoto(int catalogId)
    {
        if (!ProductCatalogPhotoCredits.TryGet(catalogId, out _) ||
            !File.Exists(Path.Combine(CatalogRootPath, $"{catalogId:0000}.jpg")))
        {
            return false;
        }

        return true;
    }

    private static string GetPathPart(string imagePath)
    {
        return Uri.TryCreate(imagePath, UriKind.Absolute, out var uri)
            ? uri.AbsolutePath
            : imagePath;
    }

    private void CopyLegacyImages()
    {
        if (PathsEqual(LegacyRootPath, RootPath) ||
            !Directory.Exists(LegacyRootPath))
        {
            return;
        }

        var copiedCount = 0;
        foreach (var sourcePath in Directory.EnumerateFiles(LegacyRootPath))
        {
            var fileName = Path.GetFileName(sourcePath);
            var extension = Path.GetExtension(fileName);
            if (!WritableExtensions.Contains(extension))
            {
                continue;
            }

            var destinationPath = Path.Combine(RootPath, fileName);
            if (File.Exists(destinationPath))
            {
                continue;
            }

            try
            {
                File.Copy(sourcePath, destinationPath, overwrite: false);
                copiedCount++;
            }
            catch (IOException) when (File.Exists(destinationPath))
            {
            }
        }

        if (copiedCount > 0)
        {
            _logger.LogInformation(
                "Copied {CopiedCount} legacy product images into configured storage.",
                copiedCount);
        }
    }

    private static bool PathsEqual(string left, string right)
    {
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        return string.Equals(
            Path.GetFullPath(left).TrimEnd(Path.DirectorySeparatorChar),
            Path.GetFullPath(right).TrimEnd(Path.DirectorySeparatorChar),
            comparison);
    }
}

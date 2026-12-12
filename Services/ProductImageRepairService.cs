using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.Models;

namespace ShopAPI.Services;

public sealed record ProductImageRepairReport(
    int UpdatedProductCount,
    IReadOnlyList<int> ProductIdsWithoutPhoto);

public sealed class ProductImageRepairService
{
    private readonly AppDbContext _context;
    private readonly ProductImageStorage _imageStorage;
    private readonly ILogger<ProductImageRepairService> _logger;

    public ProductImageRepairService(
        AppDbContext context,
        ProductImageStorage imageStorage,
        ILogger<ProductImageRepairService> logger)
    {
        _context = context;
        _imageStorage = imageStorage;
        _logger = logger;
    }

    public async Task<ProductImageRepairReport> RepairAsync(
        CancellationToken cancellationToken = default)
    {
        var catalogItems = await _context.ProductCatalogItems
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var photoItems = catalogItems
            .Where(item => _imageStorage.HasVerifiedCatalogPhoto(item.Id) &&
                           item.ImagePath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(item => item.Id);

        var products = await _context.Products
            .IgnoreQueryFilters()
            .OrderBy(product => product.Id)
            .ToListAsync(cancellationToken);

        var updatedCount = 0;
        var productsWithoutPhoto = new List<int>();
        foreach (var product in products)
        {
            var repairedPath = ResolveProductImagePath(
                product,
                photoItems.Values);

            if (repairedPath is null)
            {
                continue;
            }

            if (!string.Equals(
                    product.ProductImage,
                    repairedPath,
                    StringComparison.Ordinal))
            {
                product.ProductImage = repairedPath;
                updatedCount++;
            }

            if (string.IsNullOrEmpty(repairedPath))
            {
                productsWithoutPhoto.Add(product.Id);
            }
        }

        if (updatedCount > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation(
            "Product image repair completed: {UpdatedCount} products updated; {NoPhotoCount} products have no available verified photo. Product IDs: {ProductIds}",
            updatedCount,
            productsWithoutPhoto.Count,
            string.Join(",", productsWithoutPhoto));

        return new ProductImageRepairReport(updatedCount, productsWithoutPhoto);
    }

    private string? ResolveProductImagePath(
        Product product,
        IEnumerable<ProductCatalogItem> photoItems)
    {
        if (_imageStorage.TryGetCatalogImageFileName(
                product.ProductImage,
                out var catalogId,
                out _))
        {
            return photoItems.Any(item => item.Id == catalogId)
                ? $"catalog/{catalogId:0000}.jpg"
                : string.Empty;
        }

        if (_imageStorage.TryGetStoredImageFileName(
                product.ProductImage,
                out var fileName))
        {
            if (_imageStorage.StoredImageExists(fileName))
            {
                return $"images/{fileName}";
            }

            return TryFindCatalogPhoto(
                    product.ProductName,
                    photoItems,
                    out var replacementForMissingUpload)
                ? $"catalog/{replacementForMissingUpload.Id:0000}.jpg"
                : string.Empty;
        }

        if (string.IsNullOrWhiteSpace(product.ProductImage))
        {
            return TryFindCatalogPhoto(
                    product.ProductName,
                    photoItems,
                    out var replacementForEmptyPath)
                ? $"catalog/{replacementForEmptyPath.Id:0000}.jpg"
                : string.Empty;
        }

        if (Uri.TryCreate(product.ProductImage, UriKind.Absolute, out _))
        {
            return null;
        }

        return string.Empty;
    }

    private static bool TryFindCatalogPhoto(
        string productName,
        IEnumerable<ProductCatalogItem> photoItems,
        out ProductCatalogItem match)
    {
        var normalizedName = productName?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            match = null!;
            return false;
        }

        var candidates = photoItems
            .Where(item =>
                string.Equals(
                    normalizedName,
                    item.EnglishName,
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(
                    normalizedName,
                    item.MarathiName,
                    StringComparison.Ordinal) ||
                string.Equals(
                    normalizedName,
                    $"{item.EnglishName} ({item.MarathiName})",
                    StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToList();

        if (candidates.Count == 1)
        {
            match = candidates[0];
            return true;
        }

        match = null!;
        return false;
    }
}

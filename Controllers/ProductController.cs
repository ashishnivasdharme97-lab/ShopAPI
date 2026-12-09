using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs.Product;
using ShopAPI.Models;

namespace ShopAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "User,Admin")]
    public class ProductController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ProductController> _logger;
        private readonly IConfiguration _configuration;

        public ProductController(
            AppDbContext context,
            ILogger<ProductController> logger,
            IConfiguration configuration)
        {
            _context = context;
            _logger = logger;
            _configuration = configuration;
        }

        // Add Product


[HttpPost]
[Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
public async Task<IActionResult> Add([FromForm] CreateProductDto dto)
{
    try
    {
        if (!await _context.Categories.AnyAsync(category => category.Id == dto.CategoryId))
        {
            return BadRequest(new { message = "Category was not found in this store." });
        }

        if (!Directory.Exists("wwwroot/images"))
        {
            Directory.CreateDirectory("wwwroot/images");
        }

        string imagePath = "";

        if (dto.ProductImage != null)
        {
            var fileName = Guid.NewGuid() +
                           Path.GetExtension(dto.ProductImage.FileName);

            var path = Path.Combine("wwwroot/images", fileName);

            using (var stream = new FileStream(path, FileMode.Create))
            {
                await dto.ProductImage.CopyToAsync(stream);
            }

            imagePath = "images/" + fileName;
        }

        var product = new Product
        {
            ProductName = dto.ProductName,
            Description = dto.Description,
            Price = dto.Price,
            Quantity = dto.Quantity,
            CategoryId = dto.CategoryId,
            ProductImage = imagePath,
            CreatedDate = DateTime.UtcNow
        };

        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        return Ok(product);
    }
    catch (Exception ex)
    {
    return BadRequest(ex.ToString());
    }
}
        [HttpPost("bulk")]
        [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
        [ProducesResponseType<BulkCreateProductsResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<BulkCreateProductsResponse>> AddBulk(
            [FromForm] BulkCreateProductsDto dto,
            CancellationToken cancellationToken)
        {
            if (_context.CurrentStoreId is not int storeId ||
                !int.TryParse(User.FindFirst("StoreId")?.Value, out var claimStoreId) ||
                claimStoreId != storeId)
            {
                return Forbid();
            }

            if (dto.Products is null || dto.Products.Count == 0)
            {
                return BadRequest(new { message = "At least one product is required." });
            }

            var results = new List<BulkCreateProductItemResult>(dto.Products.Count);
            for (var index = 0; index < dto.Products.Count; index++)
            {
                var item = dto.Products[index];
                var name = item.ProductName?.Trim();
                if (string.IsNullOrWhiteSpace(name) || name.Length > 200)
                {
                    results.Add(Failure(index, "invalid_product_name",
                        "Product name is required and must be at most 200 characters."));
                    continue;
                }

                if (item.Price <= 0)
                {
                    results.Add(Failure(index, "invalid_price",
                        "Price must be greater than zero."));
                    continue;
                }

                if (item.Quantity < 0)
                {
                    results.Add(Failure(index, "invalid_quantity",
                        "Quantity cannot be negative."));
                    continue;
                }

                if (item.CategoryId <= 0 ||
                    !await _context.Categories.AnyAsync(
                        category => category.Id == item.CategoryId,
                        cancellationToken))
                {
                    results.Add(Failure(index, "category_not_found",
                        "Category was not found in this store."));
                    continue;
                }

                string imagePath;
                string physicalImagePath;
                if (item.ProductImage is { Length: > 0 })
                {
                    try
                    {
                        (imagePath, physicalImagePath) = await SaveProductImageAsync(
                            item.ProductImage,
                            cancellationToken);
                    }
                    catch (IOException exception)
                    {
                        _logger.LogWarning(exception,
                            "Could not save product image for bulk item {ItemIndex}.", index);
                        results.Add(Failure(index, "image_save_failed",
                            "The product image could not be saved."));
                        continue;
                    }
                    catch (UnauthorizedAccessException exception)
                    {
                        _logger.LogWarning(exception,
                            "Could not save product image for bulk item {ItemIndex}.", index);
                        results.Add(Failure(index, "image_save_failed",
                            "The product image could not be saved."));
                        continue;
                    }
                }
                else
                {
                    var catalogItem = await FindCatalogItemAsync(
                        item.ProductCatalogId,
                        name,
                        cancellationToken);
                    var catalogImageUrl = GetCatalogImageUrl(catalogItem);
                    if (catalogImageUrl is null)
                    {
                        results.Add(Failure(
                            index,
                            "catalog_image_not_found",
                            "Upload an image or provide a matching product catalog item."));
                        continue;
                    }

                    imagePath = catalogImageUrl;
                    physicalImagePath = string.Empty;
                }

                var product = new Product
                {
                    ProductName = name,
                    Description = string.Empty,
                    Price = item.Price,
                    Quantity = item.Quantity,
                    CategoryId = item.CategoryId,
                    ProductImage = imagePath,
                    CreatedDate = DateTime.UtcNow
                };

                _context.Products.Add(product);
                try
                {
                    await _context.SaveChangesAsync(cancellationToken);
                    results.Add(new BulkCreateProductItemResult(
                        index,
                        true,
                        product.Id,
                        null,
                        null));
                }
                catch (DbUpdateException exception)
                {
                    _logger.LogError(exception,
                        "Could not persist bulk product item {ItemIndex} for store {StoreId}.",
                        index,
                        storeId);
                    _context.Entry(product).State = EntityState.Detached;
                    TryDeleteProductImage(physicalImagePath, index);
                    results.Add(Failure(index, "product_save_failed",
                        "The product could not be saved."));
                }
            }

            return Ok(new BulkCreateProductsResponse(results));
        }

        private static BulkCreateProductItemResult Failure(
            int index,
            string errorCode,
            string message)
        {
            return new BulkCreateProductItemResult(
                index,
                false,
                null,
                errorCode,
                message);
        }

        private async Task<ProductCatalogItem?> FindCatalogItemAsync(
            int? catalogId,
            string productName,
            CancellationToken cancellationToken)
        {
            if (catalogId is int id)
            {
                return await _context.ProductCatalogItems
                    .AsNoTracking()
                    .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
            }

            var catalogItems = await _context.ProductCatalogItems
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            return catalogItems.FirstOrDefault(item =>
                string.Equals(
                    $"{item.EnglishName} ({item.MarathiName})",
                    productName,
                    StringComparison.OrdinalIgnoreCase));
        }

        private string? GetCatalogImageUrl(ProductCatalogItem? catalogItem)
        {
            if (catalogItem is null ||
                string.IsNullOrWhiteSpace(catalogItem.ImagePath) ||
                catalogItem.ImagePath.StartsWith('/') ||
                catalogItem.ImagePath.Contains("..", StringComparison.Ordinal))
            {
                return null;
            }

            var imageBaseUrl = _configuration["ProductCatalog:ImageBaseUrl"];
            if (!Uri.TryCreate(imageBaseUrl, UriKind.Absolute, out var imageBaseUri) ||
                (imageBaseUri.Scheme != Uri.UriSchemeHttps &&
                 imageBaseUri.Scheme != Uri.UriSchemeHttp))
            {
                return null;
            }

            return new Uri(
                new Uri(imageBaseUri.AbsoluteUri.TrimEnd('/') + "/"),
                catalogItem.ImagePath).AbsoluteUri;
        }

        private static string GetProductImageUrl(string imagePath)
        {
            return Uri.TryCreate(imagePath, UriKind.Absolute, out _)
                ? imagePath
                : $"https://shopapi-5amg.onrender.com/{imagePath}";
        }

        private async Task<(string ImagePath, string PhysicalPath)> SaveProductImageAsync(
            IFormFile? image,
            CancellationToken cancellationToken)
        {
            if (image is null || image.Length == 0)
            {
                return (string.Empty, string.Empty);
            }

            var folderPath = Path.Combine("wwwroot", "images");
            Directory.CreateDirectory(folderPath);

            var fileName = Guid.NewGuid() + Path.GetExtension(image.FileName);
            var physicalPath = Path.Combine(folderPath, fileName);
            try
            {
                await using var stream = new FileStream(
                    physicalPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None);
                await image.CopyToAsync(stream, cancellationToken);
            }
            catch (IOException)
            {
                TryDeleteProductImage(physicalPath, -1);
                throw;
            }
            catch (UnauthorizedAccessException)
            {
                TryDeleteProductImage(physicalPath, -1);
                throw;
            }

            return ("images/" + fileName, physicalPath);
        }

        private void TryDeleteProductImage(string physicalPath, int itemIndex)
        {
            if (string.IsNullOrEmpty(physicalPath) || !System.IO.File.Exists(physicalPath))
            {
                return;
            }

            try
            {
                System.IO.File.Delete(physicalPath);
            }
            catch (IOException exception)
            {
                _logger.LogWarning(exception,
                    "Could not remove the image for bulk item {ItemIndex}.", itemIndex);
            }
            catch (UnauthorizedAccessException exception)
            {
                _logger.LogWarning(exception,
                    "Could not remove the image for bulk item {ItemIndex}.", itemIndex);
            }
        }

        // Get All Products

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var data = await _context.Products
                .Include(x => x.Category)
                .Select(x => new ProductResponseDto
                {
                    Id = x.Id,
                    ProductName = x.ProductName,
                    Description = x.Description,
                    Price = x.Price,
                    Quantity = x.Quantity,
                    ProductImage = GetProductImageUrl(x.ProductImage),
                    CategoryName = x.Category.CategoryName
                })
                .ToListAsync();

            return Ok(data);
        }


[HttpGet("low-stock")]
public async Task<IActionResult> GetLowStockProducts()
{
    var products = await _context.Products
        .Where(x => x.Quantity <= 3)
        .Select(x => new
        {
            x.Id,
            x.ProductName,
            x.Quantity,
            CategoryName = x.Category.CategoryName
        })
        .ToListAsync();

    return Ok(products);
}
        [HttpGet("category/{categoryId}")]
public IActionResult GetProductsByCategory(int categoryId)
{
    var products = _context.Products
        .Where(x => x.CategoryId == categoryId)
        .Select(x => new
        {
            x.Id,
            x.ProductName,
            x.Description,
            x.Price,
            x.Quantity,
            x.ProductImage,
            x.CategoryId,
            CategoryName = x.Category.CategoryName
        })
        .ToList();

    return Ok(products);
}
    }
}
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs.Product;
using ShopAPI.Models;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/product-catalog")]
[Authorize(Roles = "User,Admin")]
public sealed class ProductCatalogController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;

    public ProductCatalogController(
        AppDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    [HttpGet]
    [ProducesResponseType<ProductCatalogPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductCatalogPageDto>> Get(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 200,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 200)
        {
            return BadRequest(new
            {
                message = "Page must be at least 1 and pageSize must be between 1 and 200."
            });
        }

        var query = _context.ProductCatalogItems.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var englishTerm = term.ToLowerInvariant();
            query = query.Where(item =>
                item.EnglishName.ToLower().Contains(englishTerm) ||
                item.MarathiName.Contains(term));
        }

        var imageBaseUrl = _configuration["ProductCatalog:ImageBaseUrl"];
        if (string.IsNullOrWhiteSpace(imageBaseUrl) ||
            !Uri.TryCreate(imageBaseUrl, UriKind.Absolute, out var imageBaseUri) ||
            (imageBaseUri.Scheme != Uri.UriSchemeHttps &&
             imageBaseUri.Scheme != Uri.UriSchemeHttp))
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                message = "Product catalog image host is not configured as an absolute HTTP(S) URL."
            });
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var offset = ((long)page - 1) * pageSize;
        var items = offset > int.MaxValue
            ? []
            : await query
                .OrderBy(item => item.Id)
                .Skip((int)offset)
                .Take(pageSize)
                .Select(item => new
                {
                    item.Id,
                    item.EnglishName,
                    item.MarathiName,
                    item.ImagePath
                })
                .ToListAsync(cancellationToken);

        if (items.Any(item => string.IsNullOrWhiteSpace(item.ImagePath)))
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                message = "A product catalog image path is missing."
            });
        }

        var responseItems = items.Select(item =>
        {
            ProductCatalogPhotoCredits.TryGet(item.Id, out var photoCredit);
            var licenseUrl = photoCredit?.LicenseUrl;
            return new ProductCatalogItemDto(
                item.Id,
                item.EnglishName,
                item.MarathiName,
                new Uri(
                    new Uri(imageBaseUri.AbsoluteUri.TrimEnd('/') + "/"),
                    item.ImagePath).AbsoluteUri,
                photoCredit?.Attribution,
                string.IsNullOrWhiteSpace(licenseUrl)
                    ? null
                    : licenseUrl,
                photoCredit?.SourceUrl);
        }).ToList();

        return Ok(new ProductCatalogPageDto(page, pageSize, totalCount, responseItems));
    }
}

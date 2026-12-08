using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs.Product;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/product-catalog")]
[Authorize(Roles = "User,Admin")]
public sealed class ProductCatalogController : ControllerBase
{
    private readonly AppDbContext _context;

    public ProductCatalogController(AppDbContext context)
    {
        _context = context;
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

        var totalCount = await query.CountAsync(cancellationToken);
        var offset = ((long)page - 1) * pageSize;
        var items = offset > int.MaxValue
            ? []
            : await query
                .OrderBy(item => item.Id)
                .Skip((int)offset)
                .Take(pageSize)
                .Select(item => new ProductCatalogItemDto(
                    item.Id,
                    item.EnglishName,
                    item.MarathiName))
                .ToListAsync(cancellationToken);

        return Ok(new ProductCatalogPageDto(page, pageSize, totalCount, items));
    }
}

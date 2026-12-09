using Microsoft.AspNetCore.Http;

namespace ShopAPI.DTOs.Product;

/// <summary>Multipart form payload containing products to create in one request.</summary>
public sealed class BulkCreateProductsDto
{
    public List<BulkCreateProductItemDto>? Products { get; set; }
}

/// <summary>One product and its optional image in a bulk create request.</summary>
public sealed class BulkCreateProductItemDto
{
    public string? ProductName { get; set; }
    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public int CategoryId { get; set; }
    public IFormFile? ProductImage { get; set; }
    public int? ProductCatalogId { get; set; }
}

/// <summary>Result of processing a single product in a bulk create request.</summary>
public sealed record BulkCreateProductItemResult(
    int Index,
    bool Success,
    int? ProductId,
    string? ErrorCode,
    string? Message);

/// <summary>Per-item results returned by the bulk product create endpoint.</summary>
public sealed record BulkCreateProductsResponse(
    IReadOnlyList<BulkCreateProductItemResult> Results);

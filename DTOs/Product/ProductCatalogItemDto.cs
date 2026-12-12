namespace ShopAPI.DTOs.Product;

/// <summary>A common product name available in English and Marathi.</summary>
public sealed record ProductCatalogItemDto(
    int Id,
    string EnglishName,
    string MarathiName,
    string ImageUrl,
    string? ImageAttribution,
    string? ImageLicenseUrl,
    string? ImageSourceUrl);

/// <summary>A paginated page of bilingual product catalog entries.</summary>
public sealed record ProductCatalogPageDto(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<ProductCatalogItemDto> Items);

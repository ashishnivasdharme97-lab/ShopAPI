namespace ShopAPI.DTOs;

/// <summary>Bearer token returned after successful authentication.</summary>
public sealed record AuthTokenResponse(
    string Token,
    string AccessToken,
    string TokenType,
    string Role,
    DateTimeOffset ExpiresAtUtc,
    int StoreId,
    string StoreCode,
    string StoreName,
    int? UserId = null,
    string? Name = null,
    string? Email = null,
    IReadOnlyCollection<AccessibleShopDto>? Shops = null);

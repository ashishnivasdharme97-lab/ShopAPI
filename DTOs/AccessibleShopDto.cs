namespace ShopAPI.DTOs;

public sealed record AccessibleShopDto(
    int StoreId,
    string StoreName,
    string StoreCode,
    string Role,
    string MembershipStatus,
    string StoreStatus);

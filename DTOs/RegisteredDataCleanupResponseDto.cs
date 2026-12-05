namespace ShopAPI.DTOs;

/// <summary>Counts of shop and customer records deleted by the cleanup operation.</summary>
public sealed record RegisteredDataCleanupResponseDto(
    long Shops,
    long CustomerAndShopAccounts,
    long Categories,
    long Products,
    long ProductRequests,
    long PendingItems,
    long FestivalSchedules,
    long Sales,
    long Udharis,
    long SaleItems,
    long Notifications,
    long NotificationOutboxMessages,
    long DeviceTokens,
    long StoreMemberships,
    long StoreJoinRequests);

namespace ShopAPI.DTOs;

/// <summary>Notification for the authenticated user in the selected store.</summary>
public sealed record NotificationResponseDto(
    int Id,
    int? UserId,
    int StoreId,
    string Type,
    string? NotificationType,
    string Title,
    string Message,
    int? RequestId,
    int? ReservationId,
    DateTime CreatedAtUtc,
    DateTime CreatedAt,
    bool IsRead,
    DateTime? ReadAtUtc,
    string? EventKey);

using ShopAPI.Models;

namespace ShopAPI.Services;

public static class NotificationPushPayload
{
    public static IReadOnlyDictionary<string, string> Create(
        Notification notification,
        int notificationId)
    {
        var data = new Dictionary<string, string>
        {
            ["notificationId"] = notificationId.ToString(),
            ["eventKey"] = notification.EventKey ?? string.Empty,
            ["storeId"] = notification.StoreId.ToString()
        };

        var type = notification.NotificationType ?? "general";
        data["type"] = type;
        data["notificationType"] = type;

        if (notification.ReservationId is int reservationId)
        {
            data["reservationId"] = reservationId.ToString();
        }

        if (notification.RequestId is int requestId)
        {
            data["requestId"] = requestId.ToString();
        }

        return data;
    }
}

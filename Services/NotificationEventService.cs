using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.Models;

namespace ShopAPI.Services
{
    public sealed class NotificationEventService
    {
        public const string BroadcastTopic = "kirana_store_announcements";

        private readonly AppDbContext _context;
        private readonly StoreContext _storeContext;

        public NotificationEventService(
            AppDbContext context,
            StoreContext storeContext)
        {
            _context = context;
            _storeContext = storeContext;
        }

        public async Task CreateAsync(
            int recipientUserId,
            string message,
            string eventKey,
            CancellationToken cancellationToken,
            string? notificationType = null,
            int? reservationId = null,
            int? requestId = null,
            string? title = null,
            int? storeId = null)
        {
            var recipientStoreId = storeId ?? _storeContext.StoreId
                ?? throw new InvalidOperationException("A store must be selected for notifications.");

            if (recipientUserId <= 0 || recipientStoreId <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(recipientUserId),
                    "A valid notification recipient and store are required.");
            }

            var transaction = _context.Database.CurrentTransaction is null
                ? await _context.Database.BeginTransactionAsync(cancellationToken)
                : null;

            try
            {
                if (await _context.Notifications
                        .IgnoreQueryFilters()
                        .AnyAsync(
                        notification =>
                            notification.StoreId == recipientStoreId &&
                            notification.EventKey == eventKey,
                        cancellationToken))
                {
                    if (transaction is not null)
                    {
                        await transaction.CommitAsync(cancellationToken);
                    }

                    return;
                }

                var now = DateTime.UtcNow;
                var notification = new Notification
                {
                    UserId = recipientUserId,
                    StoreId = recipientStoreId,
                    Title = title ?? "Kirana Store",
                    Message = message,
                    IsRead = false,
                    CreatedAt = now,
                    EventKey = eventKey,
                    NotificationType = notificationType,
                    RequestId = requestId,
                    ReservationId = reservationId
                };

                _context.Notifications.Add(notification);
                await _context.SaveChangesAsync(cancellationToken);

                var activeDeviceTokenIds = await _context.DeviceTokens
                    .Where(deviceToken =>
                        deviceToken.UserId == recipientUserId && deviceToken.IsActive)
                    .Select(deviceToken => deviceToken.Id)
                    .ToListAsync(cancellationToken);

                foreach (var deviceTokenId in activeDeviceTokenIds)
                {
                    _context.NotificationOutboxMessages.Add(new NotificationOutboxMessage
                    {
                        NotificationId = notification.Id,
                        DeviceTokenId = deviceTokenId,
                        NextAttemptAt = now
                    });
                }

                await _context.SaveChangesAsync(cancellationToken);

                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }
            }
            finally
            {
                if (transaction is not null)
                {
                    await transaction.DisposeAsync();
                }
            }
        }

        public async Task CreateBroadcastAsync(
            string message,
            string eventKey,
            int storeId,
            CancellationToken cancellationToken)
        {
            if (await _context.Notifications
                    .IgnoreQueryFilters()
                    .AnyAsync(
                    notification =>
                        notification.StoreId == storeId &&
                        notification.EventKey == eventKey,
                    cancellationToken))
            {
                return;
            }

            var transaction = _context.Database.CurrentTransaction is null
                ? await _context.Database.BeginTransactionAsync(cancellationToken)
                : null;

            try
            {
                var notification = new Notification
                {
                    UserId = null,
                    StoreId = storeId,
                    Title = "Kirana Store",
                    Message = message,
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow,
                    EventKey = eventKey,
                    NotificationType = "festival"
                };

                _context.Notifications.Add(notification);
                await _context.SaveChangesAsync(cancellationToken);

                _context.NotificationOutboxMessages.Add(new NotificationOutboxMessage
                {
                    NotificationId = notification.Id,
                    Topic = GetBroadcastTopic(storeId),
                    NextAttemptAt = DateTime.UtcNow
                });

                await _context.SaveChangesAsync(cancellationToken);

                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }
            }
            finally
            {
                if (transaction is not null)
                {
                    await transaction.DisposeAsync();
                }
            }

        }

        public static string GetBroadcastTopic(int storeId)
        {
            return $"{BroadcastTopic}_{storeId}";
        }
    }
}
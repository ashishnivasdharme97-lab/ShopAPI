using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class NotificationController : ControllerBase
{
    private readonly AppDbContext _context;

    public NotificationController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("my")]
    [Authorize(Roles = "User,Admin")]
    [ProducesResponseType(typeof(List<NotificationResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMyNotifications(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new
            {
                message = "User ID is missing or invalid in the token."
            });
        }

        if (!TryGetStoreId(out var storeId))
        {
            return Forbid();
        }

        var notifications = await _context.Notifications
            .AsNoTracking()
            .Where(notification =>
                notification.UserId == userId &&
                notification.StoreId == storeId)
            .OrderByDescending(notification => notification.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(notifications.Select(ToResponse));
    }

    [HttpPut("read/{id:int}")]
    [Authorize(Roles = "User,Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkAsRead(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new
            {
                message = "User ID is missing or invalid in the token."
            });
        }

        if (!TryGetStoreId(out var storeId))
        {
            return Forbid();
        }

        var notification = await _context.Notifications
            .FirstOrDefaultAsync(
                item =>
                    item.Id == id &&
                    item.UserId == userId &&
                    item.StoreId == storeId,
                cancellationToken);

        if (notification is null)
        {
            return NotFound(new { message = "Notification not found." });
        }

        notification.IsRead = true;
        notification.ReadAtUtc ??= DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new { message = "Notification marked as read." });
    }

    [HttpPut("read")]
    [Authorize(Roles = "User,Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> MarkMyNotificationsAsRead(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new
            {
                message = "User ID is missing or invalid in the token."
            });
        }

        if (!TryGetStoreId(out var storeId))
        {
            return Forbid();
        }

        var readAtUtc = DateTime.UtcNow;
        var updatedCount = await _context.Notifications
            .Where(notification =>
                notification.UserId == userId &&
                notification.StoreId == storeId &&
                !notification.IsRead)
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(notification => notification.IsRead, true)
                    .SetProperty(notification => notification.ReadAtUtc, readAtUtc),
                cancellationToken);

        return Ok(new
        {
            message = "Notifications marked as read.",
            updatedCount
        });
    }

    private static NotificationResponseDto ToResponse(Notification notification)
    {
        return new NotificationResponseDto(
            notification.Id,
            notification.UserId,
            notification.StoreId,
            notification.NotificationType ?? "general",
            notification.NotificationType,
            notification.Title ?? "Kirana Store",
            notification.Message,
            notification.RequestId,
            notification.ReservationId,
            AsUtc(notification.CreatedAt),
            AsUtc(notification.CreatedAt),
            notification.IsRead,
            notification.ReadAtUtc is DateTime readAtUtc
                ? AsUtc(readAtUtc)
                : null,
            notification.EventKey);
    }

    private static DateTime AsUtc(DateTime dateTime)
    {
        return dateTime.Kind switch
        {
            DateTimeKind.Utc => dateTime,
            DateTimeKind.Local => dateTime.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
        };
    }

    private bool TryGetUserId(out int userId)
    {
        var userIdClaim =
            User.FindFirst("UserId") ??
            User.FindFirst(ClaimTypes.NameIdentifier) ??
            User.FindFirst("sub");

        return int.TryParse(userIdClaim?.Value, out userId) && userId > 0;
    }

    private bool TryGetStoreId(out int storeId)
    {
        return int.TryParse(User.FindFirst("StoreId")?.Value, out storeId) && storeId > 0;
    }
}

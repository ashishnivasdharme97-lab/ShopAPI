using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/product-reservations")]
[Authorize]
public sealed class ProductReservationsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly StoreContext _storeContext;
    private readonly NotificationEventService _notificationEvents;

    public ProductReservationsController(
        AppDbContext context,
        StoreContext storeContext,
        NotificationEventService notificationEvents)
    {
        _context = context;
        _storeContext = storeContext;
        _notificationEvents = notificationEvents;
    }

    [HttpPost]
    [Authorize(Roles = "User,Admin")]
    [ProducesResponseType<ProductReservationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromBody] CreateProductReservationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid authenticated user is required." });
        }

        if (!TryGetStoreId(out var storeId) || !IsCustomer())
        {
            return Forbid();
        }

        if (!await HasActiveMembershipAsync(userId, storeId, cancellationToken))
        {
            return Forbid();
        }

        var customerName = await _context.Users
            .IgnoreQueryFilters()
            .Where(user => user.Id == userId)
            .Select(user => user.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (customerName is null)
        {
            return Unauthorized(new { message = "A valid authenticated user is required." });
        }

        if (string.IsNullOrWhiteSpace(request.ProductName))
        {
            return BadRequest(new { message = "Product name is required." });
        }

        if (request.RequestedPickupAt <= DateTimeOffset.UtcNow)
        {
            return BadRequest(new { message = "Requested pickup time must be in the future." });
        }

        var reservation = new ProductReservation
        {
            UserId = userId,
            CustomerName = customerName,
            ProductName = request.ProductName.Trim(),
            Quantity = request.Quantity,
            RequestedPickupAt = request.RequestedPickupAt.ToUniversalTime(),
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            Status = ProductReservationStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        _context.ProductReservations.Add(reservation);
        await _context.SaveChangesAsync(cancellationToken);
        await NotifyShopkeepersAsync(reservation, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return CreatedAtAction(
            nameof(GetMineById),
            new { id = reservation.Id },
            ToResponse(reservation, customerName));
    }

    [HttpGet("my")]
    [Authorize(Roles = "User,Admin")]
    [ProducesResponseType(typeof(List<ProductReservationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMine(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid authenticated user is required." });
        }
        if (!TryGetStoreId(out var storeId) || !IsCustomer())
        {
            return Forbid();
        }
        if (!await HasActiveMembershipAsync(userId, storeId, cancellationToken))
        {
            return Forbid();
        }

        var reservations = await _context.ProductReservations
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(reservation =>
                reservation.StoreId == storeId &&
                reservation.UserId == userId)
            .OrderByDescending(reservation => reservation.Id)
            .ToListAsync(cancellationToken);

        return Ok(reservations.Select(reservation =>
            ToResponse(reservation)));
    }

    [HttpGet("my/{id:int}")]
    [Authorize(Roles = "User,Admin")]
    [ProducesResponseType<ProductReservationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMineById(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid authenticated user is required." });
        }
        if (!TryGetStoreId(out var storeId) || !IsCustomer())
        {
            return Forbid();
        }
        if (!await HasActiveMembershipAsync(userId, storeId, cancellationToken))
        {
            return Forbid();
        }

        var reservation = await _context.ProductReservations
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item =>
                    item.Id == id &&
                    item.StoreId == storeId &&
                    item.UserId == userId,
                cancellationToken);

        return reservation is null
            ? await NotFoundOrForbiddenAsync(id, storeId, cancellationToken)
            : Ok(ToResponse(reservation));
    }

    [HttpGet("shop")]
    [Authorize(Roles = "Admin,Staff")]
    [ProducesResponseType(typeof(List<ProductReservationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetShopReservations(CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId))
        {
            return Forbid();
        }

        var reservations = await _context.ProductReservations
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(reservation => reservation.StoreId == storeId)
            .OrderByDescending(reservation => reservation.Id)
            .ToListAsync(cancellationToken);

        return Ok(reservations.Select(reservation => ToResponse(reservation)));
    }

    /// <summary>
    /// Confirms that a ready reservation was collected. The pickup time is recorded
    /// by the server; the request contains the collector and deliverer names.
    /// </summary>
    [HttpPut("{id:int}/picked-up")]
    [Authorize(Roles = "Admin,Staff")]
    [ProducesResponseType<ProductReservationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MarkPickedUp(
        int id,
        [FromBody] PickUpProductReservationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId) || !TryGetStoreId(out var storeId))
        {
            return Forbid();
        }

        var authenticatedUserExists = await _context.Users
            .IgnoreQueryFilters()
            .AnyAsync(user => user.Id == userId, cancellationToken);
        if (!authenticatedUserExists)
        {
            return Unauthorized(new { message = "A valid authenticated user is required." });
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);
        var reservation = await GetReservationForUpdateAsync(id, storeId, cancellationToken);
        if (reservation is null)
        {
            return await NotFoundOrForbiddenAsync(id, storeId, cancellationToken);
        }
        if (reservation.Status != ProductReservationStatus.Ready)
        {
            return Conflict(new { message = "Only ready reservations can be marked picked up." });
        }

        var pickedUpAtUtc = DateTimeOffset.UtcNow;
        reservation.Status = ProductReservationStatus.PickedUp;
        reservation.PickedUpAtUtc = pickedUpAtUtc;
        reservation.PickedUpByName = request.PickedUpByName!.Trim();
        reservation.DeliveredByName = request.DeliveredByName!.Trim();
        reservation.UpdatedAt = pickedUpAtUtc;

        await _context.SaveChangesAsync(cancellationToken);
        await _notificationEvents.CreateAsync(
            reservation.UserId,
            $"Your reservation for {reservation.ProductName} was picked up.",
            $"product-reservation:{reservation.Id}:picked-up",
            cancellationToken,
            notificationType: "reservation",
            reservationId: reservation.Id,
            title: "Reservation picked up");
        await transaction.CommitAsync(cancellationToken);

        return Ok(ToResponse(reservation));
    }

    [HttpPut("{id:int}/accept")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<ProductReservationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Accept(
        int id,
        [FromBody] AcceptProductReservationRequest request,
        CancellationToken cancellationToken)
    {
        if (request.EstimatedReadyAt <= DateTimeOffset.UtcNow)
        {
            return BadRequest(new { message = "Estimated ready time must be in the future." });
        }

        if (!TryGetStoreId(out var storeId))
        {
            return Forbid();
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);
        var reservation = await GetReservationForUpdateAsync(id, storeId, cancellationToken);
        if (reservation is null)
        {
            return await NotFoundOrForbiddenAsync(id, storeId, cancellationToken);
        }
        if (reservation.Status != ProductReservationStatus.Pending)
        {
            return Conflict(new { message = "Only pending reservations can be accepted." });
        }

        reservation.Status = ProductReservationStatus.Accepted;
        reservation.EstimatedReadyAt = request.EstimatedReadyAt.ToUniversalTime();
        reservation.UpdatedAt = DateTimeOffset.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        await _notificationEvents.CreateAsync(
            reservation.UserId,
            $"Your reservation for {reservation.ProductName} was accepted. Estimated ready time: {reservation.EstimatedReadyAt:g}.",
            $"product-reservation:{reservation.Id}:accepted",
            cancellationToken,
            notificationType: "reservation",
            reservationId: reservation.Id,
            title: "Reservation accepted");
        await transaction.CommitAsync(cancellationToken);

        return Ok(ToResponse(reservation));
    }

    [HttpPut("{id:int}/reject")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<ProductReservationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reject(
        int id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)]
        RejectProductReservationRequest? request,
        CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId))
        {
            return Forbid();
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);
        var reservation = await GetReservationForUpdateAsync(id, storeId, cancellationToken);
        if (reservation is null)
        {
            return await NotFoundOrForbiddenAsync(id, storeId, cancellationToken);
        }
        if (reservation.Status != ProductReservationStatus.Pending)
        {
            return Conflict(new { message = "Only pending reservations can be rejected." });
        }

        reservation.Status = ProductReservationStatus.Rejected;
        var rejectionReason = request?.Reason?.Trim();
        reservation.Reason = string.IsNullOrEmpty(rejectionReason)
            ? null
            : rejectionReason;
        reservation.UpdatedAt = DateTimeOffset.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        var reason = reservation.Reason is null
            ? string.Empty
            : $" Reason: {reservation.Reason}";
        await _notificationEvents.CreateAsync(
            reservation.UserId,
            $"Your reservation for {reservation.ProductName} was declined.{reason}",
            $"product-reservation:{reservation.Id}:rejected",
            cancellationToken,
            notificationType: "reservation",
            reservationId: reservation.Id,
            title: "Reservation rejected");
        await transaction.CommitAsync(cancellationToken);

        return Ok(ToResponse(reservation));
    }

    [HttpPut("{id:int}/ready")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<ProductReservationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> MarkReady(
        int id,
        CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId))
        {
            return Forbid();
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);
        var reservation = await GetReservationForUpdateAsync(id, storeId, cancellationToken);
        if (reservation is null)
        {
            return await NotFoundOrForbiddenAsync(id, storeId, cancellationToken);
        }
        if (reservation.Status != ProductReservationStatus.Accepted)
        {
            return Conflict(new { message = "Only accepted reservations can be marked ready." });
        }

        reservation.Status = ProductReservationStatus.Ready;
        reservation.UpdatedAt = DateTimeOffset.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        await _notificationEvents.CreateAsync(
            reservation.UserId,
            $"Your reserved item {reservation.ProductName} (quantity {reservation.Quantity}) is ready for pickup.",
            $"product-reservation:{reservation.Id}:ready",
            cancellationToken,
            notificationType: "reservation",
            reservationId: reservation.Id,
            title: "Reservation ready");
        await transaction.CommitAsync(cancellationToken);

        return Ok(ToResponse(reservation));
    }

    private async Task<ProductReservation?> GetReservationForUpdateAsync(
        int id,
        int storeId,
        CancellationToken cancellationToken)
    {
        return await _context.ProductReservations
            .FromSqlInterpolated(
                $"SELECT * FROM \"ProductReservations\" WHERE \"Id\" = {id} AND \"StoreId\" = {storeId} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<IActionResult> NotFoundOrForbiddenAsync(
        int reservationId,
        int storeId,
        CancellationToken cancellationToken)
    {
        var belongsToAnotherStore = await _context.ProductReservations
            .IgnoreQueryFilters()
            .AnyAsync(
                reservation =>
                    reservation.Id == reservationId &&
                    reservation.StoreId != storeId,
                cancellationToken);

        return belongsToAnotherStore
            ? Forbid()
            : NotFound(new { message = "Reservation not found." });
    }

    private async Task NotifyShopkeepersAsync(
        ProductReservation reservation,
        CancellationToken cancellationToken)
    {
        var storeId = _storeContext.StoreId
            ?? throw new InvalidOperationException("A store must be selected for reservations.");
        var shopkeeperIds = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .Where(membership =>
                membership.StoreId == storeId &&
                membership.Status == MembershipStatus.Active &&
                (membership.Role == StoreRole.ShopOwner ||
                 membership.Role == StoreRole.Admin ||
                 membership.Role == StoreRole.Staff))
            .Select(membership => membership.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var shopkeeperId in shopkeeperIds)
        {
            await _notificationEvents.CreateAsync(
                shopkeeperId,
                $"New reservation request: {reservation.ProductName} (quantity {reservation.Quantity}).",
                $"product-reservation:{reservation.Id}:created:{shopkeeperId}",
                cancellationToken,
                notificationType: "reservation",
                reservationId: reservation.Id,
                title: "New reservation");
        }
    }

    private bool TryGetUserId(out int userId)
    {
        var claim =
            User.FindFirst("UserId") ??
            User.FindFirst(ClaimTypes.NameIdentifier) ??
            User.FindFirst("sub");
        return int.TryParse(claim?.Value, out userId) && userId > 0;
    }

    private bool TryGetStoreId(out int storeId)
    {
        return int.TryParse(User.FindFirst("StoreId")?.Value, out storeId) && storeId > 0;
    }

    private bool IsCustomer()
    {
        return User.FindFirst("StoreRole")?.Value == StoreRole.Customer;
    }

    private Task<bool> HasActiveMembershipAsync(
        int userId,
        int storeId,
        CancellationToken cancellationToken)
    {
        return _context.StoreMemberships
            .IgnoreQueryFilters()
            .AnyAsync(
                membership =>
                    membership.UserId == userId &&
                    membership.StoreId == storeId &&
                    membership.Status == MembershipStatus.Active &&
                    membership.Role == StoreRole.Customer,
                cancellationToken);
    }

    private static ProductReservationResponse ToResponse(
        ProductReservation reservation,
        string? customerName = null)
    {
        return new ProductReservationResponse(
            reservation.Id,
            customerName ?? reservation.CustomerName,
            reservation.ProductName,
            reservation.Quantity,
            reservation.RequestedPickupAt,
            reservation.EstimatedReadyAt,
            reservation.Note,
            reservation.Reason,
            reservation.Status,
            reservation.PickedUpAtUtc,
            reservation.PickedUpByName,
            reservation.DeliveredByName);
    }
}

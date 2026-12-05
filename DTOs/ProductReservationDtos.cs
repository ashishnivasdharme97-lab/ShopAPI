using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

/// <summary>Details of an item a customer wants the shop to reserve.</summary>
public sealed record CreateProductReservationRequest
{
    [Required, StringLength(150, MinimumLength = 1)]
    public required string ProductName { get; init; }

    [Range(1, 10000)]
    public int Quantity { get; init; }

    [Required]
    public DateTimeOffset RequestedPickupAt { get; init; }

    [StringLength(500)]
    public string? Note { get; init; }
}

/// <summary>Shopkeeper's estimated time for preparing a reservation.</summary>
public sealed record AcceptProductReservationRequest
{
    [Required]
    public DateTimeOffset EstimatedReadyAt { get; init; }
}

/// <summary>Optional explanation when the shopkeeper cannot fulfill a reservation.</summary>
public sealed record RejectProductReservationRequest
{
    [StringLength(300)]
    public string? Reason { get; init; }
}

/// <summary>Names of the person who collected the reservation and the person who delivered it.</summary>
public sealed record PickUpProductReservationRequest
{
    [Required]
    public string? PickedUpByName { get; init; }

    [Required]
    public string? DeliveredByName { get; init; }
}

/// <summary>Reservation details returned to the customer or shopkeeper.</summary>
/// <param name="PickedUpAtUtc">Server-recorded pickup time in UTC, when picked up.</param>
/// <param name="PickedUpByName">Name of the person who collected the reservation.</param>
/// <param name="DeliveredByName">Name of the person who delivered the reservation.</param>
public sealed record ProductReservationResponse(
    int Id,
    string? CustomerName,
    string ProductName,
    int Quantity,
    DateTimeOffset RequestedPickupAt,
    DateTimeOffset? EstimatedReadyAt,
    string? Note,
    string? Reason,
    string Status,
    DateTimeOffset? PickedUpAtUtc,
    string? PickedUpByName,
    string? DeliveredByName);

namespace ShopAPI.Models;

public sealed class ProductReservation : IStoreScoped
{
    public int Id { get; set; }
    public int StoreId { get; set; }
    public int UserId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public DateTimeOffset RequestedPickupAt { get; set; }
    public DateTimeOffset? EstimatedReadyAt { get; set; }
    public DateTimeOffset? PickedUpAtUtc { get; set; }
    public string? PickedUpByName { get; set; }
    public string? DeliveredByName { get; set; }
    public string? Note { get; set; }
    public string? Reason { get; set; }
    public string Status { get; set; } = ProductReservationStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public User User { get; set; } = null!;
}

public static class ProductReservationStatus
{
    public const string Pending = "Pending";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";
    public const string Ready = "Ready";
    public const string PickedUp = "PickedUp";
}

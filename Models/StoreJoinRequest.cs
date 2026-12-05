namespace ShopAPI.Models;

public sealed class StoreJoinRequest
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int StoreId { get; set; }
    public string Status { get; set; } = JoinRequestStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public User User { get; set; } = null!;
    public Store Store { get; set; } = null!;
}

public static class JoinRequestStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

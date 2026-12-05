namespace ShopAPI.Models;

public sealed class Store
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string StoreName { get; set; } = string.Empty;
    public string StoreCode { get; set; } = string.Empty;
    public string? RegistrationIdempotencyKey { get; set; }
    public int? OwnerUserId { get; set; }
    public string Address { get; set; } = string.Empty;
    public string? MobileNumber { get; set; }
    public string Status { get; set; } = StoreStatus.Pending;
    public bool AllowShopCodeJoining { get; set; } = true;

    public User? OwnerUser { get; set; }
    public ICollection<StoreMembership> Memberships { get; set; } = new List<StoreMembership>();
    public ICollection<StoreJoinRequest> JoinRequests { get; set; } = new List<StoreJoinRequest>();
}

public static class StoreStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Suspended = "Suspended";
}

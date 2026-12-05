namespace ShopAPI.Models;

public sealed class StoreMembership
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int StoreId { get; set; }
    public string Role { get; set; } = StoreRole.Customer;
    public string Status { get; set; } = MembershipStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public User User { get; set; } = null!;
    public Store Store { get; set; } = null!;
}

public static class StoreRole
{
    public const string ShopOwner = "ShopOwner";
    public const string Admin = "Admin";
    public const string Staff = "Staff";
    public const string Customer = "Customer";
}

public static class MembershipStatus
{
    public const string Pending = "Pending";
    public const string Active = "Active";
    public const string Blocked = "Blocked";
}

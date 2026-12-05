namespace ShopAPI.Models;

public sealed class AdminAuditLog
{
    public const int SystemActorUserId = 0;

    public int Id { get; set; }
    public int ActorUserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public int TargetId { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public static class GlobalUserRole
{
    public const string PlatformAdmin = "PlatformAdmin";
}

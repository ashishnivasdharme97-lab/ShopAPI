

using ShopAPI.Data;
using ShopAPI.Models;
namespace ShopAPI.Models
{
public class Notification : IStoreScoped
{
    public int Id { get; set; }

    public int StoreId { get; set; }

    public int? UserId { get; set; }

    public string? Title { get; set; }

    public string Message { get; set; } = string.Empty;

    public bool IsRead { get; set; } = false;

    public DateTime CreatedAt { get; set; }

    public DateTime? ReadAtUtc { get; set; }

    public string? EventKey { get; set; }

    public string? NotificationType { get; set; }

    public int? RequestId { get; set; }

    public int? ReservationId { get; set; }
}}
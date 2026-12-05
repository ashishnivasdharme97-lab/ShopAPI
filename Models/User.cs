
using ShopAPI.Data;
using ShopAPI.Models;
namespace ShopAPI.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? ShopName { get; set; }
        public string? Mobile { get; set; }
        public string PasswordHash { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Deprecated compatibility fields. New authorization uses StoreMembership.
        public int? StoreId { get; set; }
        public string Password { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string Role { get; set; } = "User";
    }
}

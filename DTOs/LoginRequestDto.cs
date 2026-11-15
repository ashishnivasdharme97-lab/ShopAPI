using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs
{
    public class LoginRequestDto
    {
        [Required, EmailAddress, StringLength(254)]
        public string Email { get; set; } = string.Empty;

        [Required, StringLength(72, MinimumLength = 1)]
        public string Password { get; set; } = string.Empty;
    }
}
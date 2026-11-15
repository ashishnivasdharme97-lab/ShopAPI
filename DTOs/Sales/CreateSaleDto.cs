using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs.Sales
{
    /// <summary>Payload for creating a bill assigned to a registered user.</summary>
    public class CreateSaleDto
    {
        [Range(1, int.MaxValue)]
        public int UserId { get; set; }

        [Required, StringLength(100, MinimumLength = 1)]
        public string IdempotencyKey { get; set; } = string.Empty;

        public decimal TotalAmount { get; set; }

        public decimal PaidAmount { get; set; }

        public decimal UdhariAmount { get; set; }

        public DateOnly? DueDate { get; set; }

        [Required, StringLength(30)]
        public string PaymentMode { get; set; } = string.Empty;

        [StringLength(200)]
        public string? CustomerName { get; set; }

        [Required, MinLength(1)]
        public List<SaleItemDto> Items { get; set; } = new();
    }
}
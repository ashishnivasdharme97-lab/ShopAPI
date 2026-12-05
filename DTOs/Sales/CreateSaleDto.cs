using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs.Sales
{
    public class CreateSaleDto
    {
        public int? UserId { get; set; }

        [StringLength(100)]
        public string? IdempotencyKey { get; set; }

        public decimal TotalAmount { get; set; }

        public decimal PaidAmount { get; set; }

        public decimal UdhariAmount { get; set; }

        public DateOnly? DueDate { get; set; }

        public string PaymentMode { get; set; } = "";

        public string? CustomerName { get; set; }

        public string? CustomerPhone { get; set; }

        public List<SaleItemDto> Items { get; set; } = new();
    }
}

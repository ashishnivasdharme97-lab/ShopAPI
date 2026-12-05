
namespace ShopAPI.Models
{
public class Sale : IStoreScoped
{
    public int Id { get; set; }

    public int StoreId { get; set; }

    public string BillNo { get; set; } = "";

    public int? UserId { get; set; }

    public User? User { get; set; }

    public string? IdempotencyKey { get; set; }

    public string? RequestHash { get; set; }

    public int? CustomerId { get; set; }

    public decimal GrandTotal { get; set; }

    public decimal PaidAmount { get; set; }

    public decimal RemainingAmount { get; set; }

    public string PaymentMode { get; set; } = "";

    public DateTime CreatedAt { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }

    public List<SaleItem> SaleItems { get; set; } = new();

    public Udhari? Udhari { get; set; }
}
}

namespace ShopAPI.DTOs
{
    /// <summary>Represents a bill balance in the authenticated user's Udhari account.</summary>
    public sealed record UdhariResponseDto(
        int Id,
        int UserId,
        int BillId,
        string BillReference,
        string CustomerName,
        decimal TotalAmount,
        decimal PaidAmount,
        decimal RemainingAmount,
        DateOnly DueDate,
        DateTime CreatedAt);
}

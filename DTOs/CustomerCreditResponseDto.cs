namespace ShopAPI.DTOs;

/// <summary>Credit balance and sale history for a registered customer in one shop.</summary>
public sealed record CustomerCreditResponseDto(
    int CustomerId,
    string CustomerName,
    string StoreName,
    string? PhoneNumber,
    decimal OutstandingUdhari,
    bool IsRegistered,
    CustomerCreditProfileResponseDto Customer,
    IReadOnlyList<CustomerCreditSaleResponseDto> Sales);

/// <summary>Basic account details included with a customer credit response.</summary>
public sealed record CustomerCreditProfileResponseDto(
    int Id,
    string Name,
    string? Email,
    string? PhoneNumber);

/// <summary>A sale entry included in a customer's credit history.</summary>
public sealed record CustomerCreditSaleResponseDto(
    int Id,
    string BillNo,
    string BillNumber,
    decimal TotalAmount,
    decimal GrandTotal,
    decimal PaidAmount,
    decimal UdhariAmount,
    decimal RemainingAmount,
    DateOnly? DueDate,
    string PaymentMode,
    DateTimeOffset CreatedAt,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<CustomerCreditSaleItemResponseDto> Items);

/// <summary>A product line included in a customer credit sale.</summary>
public sealed record CustomerCreditSaleItemResponseDto(
    int ProductId,
    decimal Rate,
    int Quantity,
    decimal Amount);

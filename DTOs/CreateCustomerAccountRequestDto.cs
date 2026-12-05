using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

/// <summary>Account details for a customer added by a shop administrator.</summary>
public sealed record CreateCustomerAccountRequestDto
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, MinLength(8), StringLength(128)]
    public required string Password { get; init; }

    [Required, StringLength(20)]
    public required string PhoneNumber { get; init; }
}

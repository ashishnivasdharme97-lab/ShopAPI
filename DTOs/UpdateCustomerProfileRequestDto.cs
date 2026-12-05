using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

/// <summary>Profile details submitted by a signed-in customer.</summary>
public sealed record UpdateCustomerProfileRequestDto
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Phone, StringLength(20)]
    public string? PhoneNumber { get; init; }
}

using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

/// <summary>Details used to create a customer account.</summary>
public sealed record RegisterRequestDto
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [StringLength(150)]
    public string? StoreName { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, MinLength(8), StringLength(128)]
    public required string Password { get; init; }

    [StringLength(20)]
    public string? PhoneNumber { get; init; }
}

using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

/// <summary>Credentials used to authenticate a registered user.</summary>
public sealed record LoginRequestDto
{
    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, StringLength(128)]
    public required string Password { get; init; }
}

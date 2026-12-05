using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

/// <summary>Details for the one-time initial PlatformAdmin registration.</summary>
public sealed record PlatformAdminBootstrapRequestDto
{
    [Required, StringLength(100)]
    public required string Name { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, MinLength(8), StringLength(128)]
    public required string Password { get; init; }
}

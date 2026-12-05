using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

/// <summary>Explicit confirmation required to delete all registered shop data.</summary>
public sealed record RegisteredDataCleanupRequestDto
{
    [Required]
    public required string Confirmation { get; init; }
}

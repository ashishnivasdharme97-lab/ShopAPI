namespace ShopAPI.DTOs;

/// <summary>Profile details of the signed-in customer.</summary>
public sealed record CustomerProfileResponseDto(
    int Id,
    string Name,
    string Email,
    string? PhoneNumber);

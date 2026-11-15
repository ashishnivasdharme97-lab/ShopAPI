namespace ShopAPI.DTOs
{
    /// <summary>Contains the public details an admin needs to select a registered customer.</summary>
    public sealed record UserListItemResponseDto(
        int Id,
        string Name,
        string Email,
        string? ShopName);
}

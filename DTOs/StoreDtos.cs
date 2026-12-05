using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

public sealed record RegisterStoreRequest(
    [param: Required, StringLength(100)] string OwnerName,
    [param: Required, EmailAddress, StringLength(254)] string Email,
    [param: Required, StringLength(20)] string Mobile,
    [param: Required, MinLength(8), StringLength(128)] string Password,
    [param: Required, StringLength(150)] string ShopName,
    [param: Required, StringLength(300)] string ShopAddress,
    [param: Required, StringLength(20)] string ShopMobileNumber,
    [param: StringLength(100)] string? IdempotencyKey = null);

public sealed record JoinStoreRequestDto(
    [param: Required, Range(1, int.MaxValue)] int StoreId);

public sealed record JoinStoreByCodeDto(
    [param: Required, StringLength(50)] string StoreCode);

public sealed record UpdateMembershipDto(
    [param: Required, StringLength(30)] string Role,
    [param: Required, StringLength(30)] string Status);

public sealed record AddMembershipDto(
    [param: Required, Range(1, int.MaxValue)] int UserId,
    [param: Required, StringLength(30)] string Role);

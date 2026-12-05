using System.ComponentModel.DataAnnotations;

namespace ShopAPI.DTOs;

public sealed record SuperAdminDashboardSummaryDto(
    int ActiveShops,
    int Customers,
    int PendingShopApprovals,
    int SuspendedAccounts);

public sealed record SuperAdminShopDto(
    int Id,
    string Name,
    string Code,
    string Status,
    string Address,
    string? MobileNumber,
    DateTimeOffset CreatedAtUtc,
    int? ShopkeeperId,
    string? ShopkeeperName,
    string? ShopkeeperEmail,
    string? ShopkeeperMobile);

public sealed record SuperAdminCustomerDto(
    int Id,
    string Name,
    string Email,
    string? Mobile,
    bool IsActive,
    DateTimeOffset CreatedAtUtc);

public sealed record SuperAdminApprovalDto(
    int Id,
    string Name,
    string Code,
    string Address,
    string? MobileNumber,
    DateTimeOffset SubmittedAtUtc,
    int? ShopkeeperId,
    string? ShopkeeperName,
    string? ShopkeeperEmail,
    string? ShopkeeperMobile);

public sealed record SuperAdminAuditLogDto(
    int Id,
    string Action,
    int ActorUserId,
    string TargetType,
    int TargetId,
    string? Reason,
    DateTimeOffset CreatedAtUtc);

public sealed record SuperAdminPagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record SuperAdminReasonRequest
{
    [Required, StringLength(1000, MinimumLength = 1)]
    public required string Reason { get; init; }
}

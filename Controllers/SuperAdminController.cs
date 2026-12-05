using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/super-admin")]
[Authorize(Roles = GlobalUserRole.PlatformAdmin)]
public sealed class SuperAdminController : ControllerBase
{
    private const int MaximumPageSize = 100;
    private readonly AppDbContext _context;

    public SuperAdminController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("dashboard/summary")]
    public async Task<ActionResult<SuperAdminDashboardSummaryDto>> GetDashboardSummary(
        CancellationToken cancellationToken)
    {
        var summary = new SuperAdminDashboardSummaryDto(
            await _context.Stores.IgnoreQueryFilters()
                .CountAsync(store => store.Status == StoreStatus.Approved, cancellationToken),
            await _context.Users.IgnoreQueryFilters()
                .CountAsync(user => user.Role == "User", cancellationToken),
            await _context.Stores.IgnoreQueryFilters()
                .CountAsync(store => store.Status == StoreStatus.Pending, cancellationToken),
            await _context.Users.IgnoreQueryFilters()
                .CountAsync(user => user.Role == "User" && !user.IsActive, cancellationToken));

        return Ok(summary);
    }

    [HttpGet("shops")]
    public async Task<ActionResult<SuperAdminPagedResponse<SuperAdminShopDto>>> GetShops(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidPagination(page, pageSize))
        {
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });
        }

        if (!IsValidStoreStatus(status))
        {
            return BadRequest(new { message = "The requested shop status is invalid." });
        }

        var shops = _context.Stores.IgnoreQueryFilters().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            shops = shops.Where(store =>
                store.StoreName.ToLower().Contains(term) ||
                store.StoreCode.ToLower().Contains(term) ||
                (store.OwnerUser != null &&
                 (store.OwnerUser.Name.ToLower().Contains(term) ||
                  store.OwnerUser.Email.ToLower().Contains(term))));
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            shops = shops.Where(store => store.Status == status);
        }

        var totalCount = await shops.CountAsync(cancellationToken);
        var items = await shops
            .OrderByDescending(store => store.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(store => new SuperAdminShopDto(
                store.Id,
                store.StoreName,
                store.StoreCode,
                store.Status,
                store.Address,
                store.MobileNumber,
                new DateTimeOffset(store.CreatedAtUtc),
                store.OwnerUser == null ? null : store.OwnerUser.Id,
                store.OwnerUser == null ? null : store.OwnerUser.Name,
                store.OwnerUser == null ? null : store.OwnerUser.Email,
                store.OwnerUser == null ? null : store.OwnerUser.Mobile))
            .ToListAsync(cancellationToken);

        return Ok(new SuperAdminPagedResponse<SuperAdminShopDto>(
            items, page, pageSize, totalCount));
    }

    [HttpGet("customers")]
    public async Task<ActionResult<SuperAdminPagedResponse<SuperAdminCustomerDto>>> GetCustomers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidPagination(page, pageSize))
        {
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });
        }
        if (!IsValidAccountStatus(status))
        {
            return BadRequest(new { message = "The requested customer status is invalid." });
        }

        var customers = _context.Users.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(user => user.Role == "User");
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            customers = customers.Where(user =>
                user.Name.ToLower().Contains(term) ||
                user.Email.ToLower().Contains(term) ||
                (user.Mobile != null && user.Mobile.Contains(term)));
        }
        if (status == "active")
        {
            customers = customers.Where(user => user.IsActive);
        }
        else if (status == "suspended")
        {
            customers = customers.Where(user => !user.IsActive);
        }

        var totalCount = await customers.CountAsync(cancellationToken);
        var items = await customers
            .OrderBy(user => user.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(user => new SuperAdminCustomerDto(
                user.Id,
                user.Name,
                user.Email,
                user.Mobile,
                user.IsActive,
                new DateTimeOffset(user.CreatedAt)))
            .ToListAsync(cancellationToken);

        return Ok(new SuperAdminPagedResponse<SuperAdminCustomerDto>(
            items, page, pageSize, totalCount));
    }

    [HttpGet("shop-approvals")]
    public async Task<ActionResult<SuperAdminPagedResponse<SuperAdminApprovalDto>>> GetShopApprovals(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidPagination(page, pageSize))
        {
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });
        }

        var pendingShops = _context.Stores.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(store => store.Status == StoreStatus.Pending);
        var totalCount = await pendingShops.CountAsync(cancellationToken);
        var items = await pendingShops
            .OrderBy(store => store.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(store => new SuperAdminApprovalDto(
                store.Id,
                store.StoreName,
                store.StoreCode,
                store.Address,
                store.MobileNumber,
                new DateTimeOffset(store.CreatedAtUtc),
                store.OwnerUser == null ? null : store.OwnerUser.Id,
                store.OwnerUser == null ? null : store.OwnerUser.Name,
                store.OwnerUser == null ? null : store.OwnerUser.Email,
                store.OwnerUser == null ? null : store.OwnerUser.Mobile))
            .ToListAsync(cancellationToken);

        return Ok(new SuperAdminPagedResponse<SuperAdminApprovalDto>(
            items, page, pageSize, totalCount));
    }

    [HttpPost("shop-approvals/{id:int}/approve")]
    public async Task<IActionResult> ApproveShop(
        int id,
        CancellationToken cancellationToken)
    {
        var store = await _context.Stores.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (store is null)
        {
            return NotFound(new { message = "Shop was not found." });
        }
        if (store.Status != StoreStatus.Pending)
        {
            return Conflict(new { message = "Only pending shops can be approved." });
        }
        if (store.OwnerUserId is not int ownerUserId)
        {
            return Conflict(new { message = "The shop has no registered owner." });
        }

        var membership = await _context.StoreMemberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.StoreId == id && item.UserId == ownerUserId,
                cancellationToken);
        if (membership is null)
        {
            membership = new StoreMembership
            {
                StoreId = id,
                UserId = ownerUserId,
                Role = StoreRole.ShopOwner,
                Status = MembershipStatus.Active,
                CreatedAt = DateTime.UtcNow
            };
            _context.StoreMemberships.Add(membership);
        }
        else
        {
            membership.Role = StoreRole.ShopOwner;
            membership.Status = MembershipStatus.Active;
        }

        store.Status = StoreStatus.Approved;
        AddAuditLog("shop.approved", "shop", id, null);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { shopId = id, status = store.Status });
    }

    [HttpPost("shop-approvals/{id:int}/reject")]
    public async Task<IActionResult> RejectShop(
        int id,
        [FromBody] SuperAdminReasonRequest request,
        CancellationToken cancellationToken)
    {
        var reason = request.Reason.Trim();
        if (reason.Length == 0)
        {
            return BadRequest(new { message = "A rejection reason is required." });
        }

        var store = await _context.Stores.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (store is null)
        {
            return NotFound(new { message = "Shop was not found." });
        }
        if (store.Status != StoreStatus.Pending)
        {
            return Conflict(new { message = "Only pending shops can be rejected." });
        }

        store.Status = StoreStatus.Rejected;
        AddAuditLog("shop.rejected", "shop", id, reason);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { shopId = id, status = store.Status, reason });
    }

    [HttpPost("shops/{id:int}/suspend")]
    public async Task<IActionResult> SuspendShop(
        int id,
        [FromBody] SuperAdminReasonRequest request,
        CancellationToken cancellationToken)
    {
        var reason = request.Reason.Trim();
        if (reason.Length == 0)
        {
            return BadRequest(new { message = "A suspension reason is required." });
        }

        var store = await _context.Stores.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (store is null)
        {
            return NotFound(new { message = "Shop was not found." });
        }
        if (store.Status != StoreStatus.Approved)
        {
            return Conflict(new { message = "Only active shops can be suspended." });
        }

        store.Status = StoreStatus.Suspended;
        AddAuditLog("shop.suspended", "shop", id, reason);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { shopId = id, status = store.Status });
    }

    [HttpPost("shops/{id:int}/reactivate")]
    public async Task<IActionResult> ReactivateShop(
        int id,
        CancellationToken cancellationToken)
    {
        var store = await _context.Stores.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (store is null)
        {
            return NotFound(new { message = "Shop was not found." });
        }
        if (store.Status != StoreStatus.Suspended)
        {
            return Conflict(new { message = "Only suspended shops can be reactivated." });
        }

        store.Status = StoreStatus.Approved;
        AddAuditLog("shop.reactivated", "shop", id, null);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { shopId = id, status = store.Status });
    }

    [HttpPost("customers/{id:int}/suspend")]
    public async Task<IActionResult> SuspendCustomer(
        int id,
        [FromBody] SuperAdminReasonRequest request,
        CancellationToken cancellationToken)
    {
        var reason = request.Reason.Trim();
        if (reason.Length == 0)
        {
            return BadRequest(new { message = "A suspension reason is required." });
        }
        if (!TryGetActorId(out var actorId))
        {
            return Forbid();
        }

        var customer = await _context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                user => user.Id == id && user.Role == "User",
                cancellationToken);
        if (customer is null)
        {
            return NotFound(new { message = "Customer was not found." });
        }
        if (customer.Id == actorId)
        {
            return Conflict(new { message = "You cannot suspend your own account through this endpoint." });
        }
        if (!customer.IsActive)
        {
            return Conflict(new { message = "The customer account is already suspended." });
        }

        customer.IsActive = false;
        AddAuditLog("customer.suspended", "customer", id, reason);
        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { customerId = id, isActive = customer.IsActive });
    }

    [HttpPost("customers/{id:int}/reactivate")]
    public async Task<IActionResult> ReactivateCustomer(
        int id,
        CancellationToken cancellationToken)
    {
        var customer = await _context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                user => user.Id == id && user.Role == "User",
                cancellationToken);
        if (customer is null)
        {
            return NotFound(new { message = "Customer was not found." });
        }
        if (!customer.IsActive)
        {
            customer.IsActive = true;
            AddAuditLog("customer.reactivated", "customer", id, null);
            await _context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            return Conflict(new { message = "The customer account is already active." });
        }

        return Ok(new { customerId = id, isActive = customer.IsActive });
    }

    [HttpGet("audit-logs")]
    public async Task<ActionResult<SuperAdminPagedResponse<SuperAdminAuditLogDto>>> GetAuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? action = null,
        [FromQuery] int? actorId = null,
        [FromQuery] string? targetType = null,
        [FromQuery] int? targetId = null,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidPagination(page, pageSize))
        {
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });
        }
        if ((actorId is <= 0) || (targetId is <= 0) ||
            (fromUtc.HasValue && toUtc.HasValue && fromUtc > toUtc))
        {
            return BadRequest(new { message = "Audit filters contain an invalid ID or date range." });
        }

        var logs = _context.AdminAuditLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(action))
        {
            logs = logs.Where(log => log.Action == action.Trim());
        }
        if (actorId.HasValue)
        {
            logs = logs.Where(log => log.ActorUserId == actorId.Value);
        }
        if (!string.IsNullOrWhiteSpace(targetType))
        {
            logs = logs.Where(log => log.TargetType == targetType.Trim());
        }
        if (targetId.HasValue)
        {
            logs = logs.Where(log => log.TargetId == targetId.Value);
        }
        if (fromUtc.HasValue)
        {
            var from = fromUtc.Value.UtcDateTime;
            logs = logs.Where(log => log.CreatedAtUtc >= from);
        }
        if (toUtc.HasValue)
        {
            var to = toUtc.Value.UtcDateTime;
            logs = logs.Where(log => log.CreatedAtUtc <= to);
        }

        var totalCount = await logs.CountAsync(cancellationToken);
        var items = await logs
            .OrderByDescending(log => log.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(log => new SuperAdminAuditLogDto(
                log.Id,
                log.Action,
                log.ActorUserId,
                log.TargetType,
                log.TargetId,
                log.Reason,
                new DateTimeOffset(log.CreatedAtUtc)))
            .ToListAsync(cancellationToken);

        return Ok(new SuperAdminPagedResponse<SuperAdminAuditLogDto>(
            items, page, pageSize, totalCount));
    }

    private void AddAuditLog(string action, string targetType, int targetId, string? reason)
    {
        if (!TryGetActorId(out var actorId))
        {
            throw new InvalidOperationException("The authenticated administrator ID is missing.");
        }

        _context.AdminAuditLogs.Add(new AdminAuditLog
        {
            ActorUserId = actorId,
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            Reason = reason,
            CreatedAtUtc = DateTime.UtcNow
        });
    }

    private bool TryGetActorId(out int actorId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                    User.FindFirstValue("UserId");
        return int.TryParse(value, out actorId) && actorId > 0;
    }

    private static bool IsValidPagination(int page, int pageSize) =>
        page > 0 &&
        pageSize is >= 1 and <= MaximumPageSize &&
        (long)(page - 1) * pageSize <= int.MaxValue;

    private static bool IsValidStoreStatus(string? status) =>
        string.IsNullOrWhiteSpace(status) ||
        status is StoreStatus.Pending or StoreStatus.Approved or
            StoreStatus.Rejected or StoreStatus.Suspended;

    private static bool IsValidAccountStatus(string? status) =>
        string.IsNullOrWhiteSpace(status) ||
        status is "active" or "suspended";
}

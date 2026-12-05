using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/store-memberships")]
[Authorize]
public sealed class StoreMembershipsController : ControllerBase
{
    private readonly AppDbContext _context;

    public StoreMembershipsController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("pending")]
    public async Task<IActionResult> Pending(CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId) ||
            !await IsStoreManager(storeId, cancellationToken))
        {
            return Forbid();
        }

        var requests = await _context.StoreJoinRequests
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(request =>
                request.StoreId == storeId &&
                request.Status == JoinRequestStatus.Pending)
            .Include(request => request.User)
            .Select(request => new
            {
                request.Id,
                request.UserId,
                userName = request.User.Name,
                email = request.User.Email,
                mobile = request.User.Mobile,
                request.Status,
                request.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(requests);
    }

    [HttpPut("requests/{requestId:int}/approve")]
    public async Task<IActionResult> Approve(
        int requestId,
        CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId) ||
            !await IsStoreManager(storeId, cancellationToken))
        {
            return Forbid();
        }

        var request = await _context.StoreJoinRequests
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.Id == requestId && item.StoreId == storeId,
                cancellationToken);
        if (request is null)
        {
            return NotFound(new { message = "Join request was not found." });
        }
        if (request.Status != JoinRequestStatus.Pending)
        {
            return Conflict(new { message = "Only pending join requests can be approved." });
        }

        var isShopOwner = await _context.Stores
            .IgnoreQueryFilters()
            .AnyAsync(
                store => store.Id == request.StoreId &&
                         store.OwnerUserId == request.UserId,
                cancellationToken);

        var membership = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.UserId == request.UserId && item.StoreId == storeId,
                cancellationToken);
        if (membership is null)
        {
            _context.StoreMemberships.Add(new StoreMembership
            {
                UserId = request.UserId,
                StoreId = storeId,
                Role = isShopOwner ? StoreRole.ShopOwner : StoreRole.Customer,
                Status = MembershipStatus.Active,
                CreatedAt = DateTime.UtcNow
            });
        }
        else
        {
            if (isShopOwner)
            {
                membership.Role = StoreRole.ShopOwner;
            }
            membership.Status = MembershipStatus.Active;
        }

        request.Status = JoinRequestStatus.Approved;
        request.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            requestId = request.Id,
            status = request.Status,
            membershipStatus = MembershipStatus.Active,
            role = isShopOwner ? StoreRole.ShopOwner : StoreRole.Customer
        });
    }

    [HttpPut("requests/{requestId:int}/reject")]
    public async Task<IActionResult> Reject(
        int requestId,
        CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId) ||
            !await IsStoreManager(storeId, cancellationToken))
        {
            return Forbid();
        }

        var request = await _context.StoreJoinRequests
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.Id == requestId && item.StoreId == storeId,
                cancellationToken);
        if (request is null)
        {
            return NotFound(new { message = "Join request was not found." });
        }
        if (request.Status != JoinRequestStatus.Pending)
        {
            return Conflict(new { message = "Only pending join requests can be rejected." });
        }

        request.Status = JoinRequestStatus.Rejected;
        request.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            requestId = request.Id,
            status = request.Status
        });
    }

    [HttpGet("members")]
    public async Task<IActionResult> Members(CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId) ||
            !await IsStoreManager(storeId, cancellationToken))
        {
            return Forbid();
        }

        var members = await _context.StoreMemberships
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(membership => membership.StoreId == storeId)
            .Include(membership => membership.User)
            .Select(membership => new
            {
                membership.Id,
                membership.UserId,
                userName = membership.User.Name,
                email = membership.User.Email,
                mobile = membership.User.Mobile,
                membership.Role,
                membership.Status,
                membership.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(members);
    }

    [HttpPost("members")]
    public async Task<IActionResult> AddMember(
        [FromBody] AddMembershipDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId) ||
            !await IsStoreOwner(storeId, cancellationToken))
        {
            return Forbid();
        }

        if (!IsAllowedRole(request.Role))
        {
            return BadRequest(new { message = "Role must be ShopOwner, Admin, Staff, or Customer." });
        }

        var membership = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.StoreId == storeId && item.UserId == request.UserId,
                cancellationToken);
        if (membership is not null)
        {
            return Conflict(new { message = "This user is already a shop member." });
        }

        _context.StoreMemberships.Add(new StoreMembership
        {
            StoreId = storeId,
            UserId = request.UserId,
            Role = request.Role,
            Status = MembershipStatus.Active,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            storeId,
            request.UserId,
            request.Role,
            status = MembershipStatus.Active
        });
    }

    [HttpPut("members/{membershipId:int}")]
    public async Task<IActionResult> UpdateMember(
        int membershipId,
        [FromBody] UpdateMembershipDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetStoreId(out var storeId) ||
            !await IsStoreOwner(storeId, cancellationToken))
        {
            return Forbid();
        }

        if (!IsAllowedRole(request.Role) ||
            request.Status is not (MembershipStatus.Pending or MembershipStatus.Active or MembershipStatus.Blocked))
        {
            return BadRequest(new { message = "Role or membership status is invalid." });
        }

        var membership = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.Id == membershipId && item.StoreId == storeId,
                cancellationToken);
        if (membership is null)
        {
            return NotFound(new { message = "Membership was not found." });
        }

        membership.Role = request.Role;
        membership.Status = request.Status;
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            membership.Id,
            membership.UserId,
            membership.Role,
            membership.Status
        });
    }

    private bool TryGetStoreId(out int storeId)
    {
        var claim = User.FindFirst("StoreId")?.Value;
        return int.TryParse(claim, out storeId) && storeId > 0;
    }

    private async Task<bool> IsStoreManager(int storeId, CancellationToken cancellationToken)
    {
        var role = User.FindFirst("StoreRole")?.Value;
        if (role is StoreRole.ShopOwner or StoreRole.Admin)
        {
            var store = await _context.Stores.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == storeId, cancellationToken);
            return store?.Status == StoreStatus.Approved;
        }
        return false;
    }

    private async Task<bool> IsStoreOwner(int storeId, CancellationToken cancellationToken)
    {
        if (User.FindFirst("StoreRole")?.Value != StoreRole.ShopOwner)
        {
            return false;
        }

        var store = await _context.Stores.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == storeId, cancellationToken);
        return store?.Status == StoreStatus.Approved;
    }

    private static bool IsAllowedRole(string role)
    {
        return role is StoreRole.ShopOwner or StoreRole.Admin or StoreRole.Staff or StoreRole.Customer;
    }
}

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/stores")]
public sealed class StoresController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly AuthTokenService _authTokenService;
    private readonly NotificationEventService _notificationEvents;

    public StoresController(
        AppDbContext context,
        IConfiguration configuration,
        AuthTokenService authTokenService,
        NotificationEventService notificationEvents)
    {
        _context = context;
        _configuration = configuration;
        _authTokenService = authTokenService;
        _notificationEvents = notificationEvents;
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterStoreRequest request,
        CancellationToken cancellationToken)
    {
        var isAuthenticated = User.Identity?.IsAuthenticated == true;
        if (!isAuthenticated && Encoding.UTF8.GetByteCount(request.Password) > 72)
        {
            return BadRequest(new { message = "Password must not exceed 72 UTF-8 bytes." });
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        User? user;
        var isNewUser = false;
        if (isAuthenticated)
        {
            if (!TryGetUserId(out var authenticatedUserId))
            {
                return Unauthorized(new { message = "A valid user is required." });
            }

            user = await _context.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    item => item.Id == authenticatedUserId,
                    cancellationToken);
            if (user is null)
            {
                return Unauthorized(new { message = "The authenticated user was not found." });
            }

            if (!user.IsActive)
            {
                return Unauthorized(new { message = "This account is inactive." });
            }
        }
        else
        {
            var email = request.Email.Trim().ToLowerInvariant();
            user = await _context.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(item => item.Email.ToLower() == email, cancellationToken);

            if (user is not null)
            {
                var passwordHash = !string.IsNullOrWhiteSpace(user.PasswordHash)
                    ? user.PasswordHash
                    : user.Password;
                var passwordValid =
                    passwordHash.StartsWith("$2", StringComparison.Ordinal)
                        ? BCrypt.Net.BCrypt.Verify(request.Password, passwordHash)
                        : System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                            Encoding.UTF8.GetBytes(passwordHash),
                            Encoding.UTF8.GetBytes(request.Password));
                if (!passwordValid)
                {
                    return Conflict(new { message = "An account with this email already exists." });
                }
                if (!user.IsActive)
                {
                    return Unauthorized(new { message = "This account is inactive." });
                }
                if (!passwordHash.StartsWith("$2", StringComparison.Ordinal))
                {
                    var upgradedHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
                    user.PasswordHash = upgradedHash;
                    user.Password = upgradedHash;
                    await _context.SaveChangesAsync(cancellationToken);
                }
            }
            else
            {
                isNewUser = true;
                var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
                user = new User
                {
                    Name = request.OwnerName.Trim(),
                    Email = email,
                    Mobile = request.Mobile.Trim(),
                    PhoneNumber = request.Mobile.Trim(),
                    PasswordHash = passwordHash,
                    Password = passwordHash,
                    Role = "User",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
            }
        }

        var shopName = request.ShopName.Trim();
        var shopAddress = request.ShopAddress.Trim();
        var shopMobileNumber = request.ShopMobileNumber.Trim();
        var registrationKey = CreateRegistrationKey(
            user.Id,
            request.IdempotencyKey,
            shopName,
            shopAddress,
            shopMobileNumber);

        var existingRegistration = await _context.Stores
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.RegistrationIdempotencyKey == registrationKey,
                cancellationToken);
        if (existingRegistration is not null)
        {
            if (existingRegistration.OwnerUserId != user.Id ||
                existingRegistration.StoreName != shopName ||
                existingRegistration.Address != shopAddress ||
                existingRegistration.MobileNumber != shopMobileNumber)
            {
                return Conflict(new
                {
                    message = "The idempotency key was already used for a different shop registration."
                });
            }

            var existingMembership = await _context.StoreMemberships
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    membership =>
                        membership.UserId == user.Id &&
                        membership.StoreId == existingRegistration.Id,
                    cancellationToken);
            if (existingMembership is null)
            {
                existingMembership = new StoreMembership
                {
                    UserId = user.Id,
                    StoreId = existingRegistration.Id,
                    Role = StoreRole.ShopOwner,
                    Status = existingRegistration.Status == StoreStatus.Approved
                        ? MembershipStatus.Active
                        : MembershipStatus.Pending,
                    CreatedAt = DateTime.UtcNow
                };
                _context.StoreMemberships.Add(existingMembership);
                await _context.SaveChangesAsync(cancellationToken);
            }
            if (existingRegistration.Status == StoreStatus.Pending)
            {
                existingRegistration.Status = StoreStatus.Approved;
                existingMembership.Status = MembershipStatus.Active;
                _context.AdminAuditLogs.Add(new AdminAuditLog
                {
                    ActorUserId = AdminAuditLog.SystemActorUserId,
                    Action = "shop.auto_approved",
                    TargetType = "shop",
                    TargetId = existingRegistration.Id,
                    Reason = "Automatically approved during registration retry.",
                    CreatedAtUtc = DateTime.UtcNow
                });
                await _context.SaveChangesAsync(cancellationToken);
            }
            else if (existingRegistration.Status == StoreStatus.Approved &&
                     existingMembership.Status == MembershipStatus.Pending)
            {
                existingMembership.Status = MembershipStatus.Active;
                await _context.SaveChangesAsync(cancellationToken);
            }
            if (existingRegistration.OwnerUserId == user.Id &&
                existingMembership.Role != StoreRole.ShopOwner)
            {
                existingMembership.Role = StoreRole.ShopOwner;
                await _context.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            var existingAuthResponse = await _authTokenService.CreateAsync(
                user,
                cancellationToken);
            return Ok(new
            {
                token = existingAuthResponse.Token,
                accessToken = existingAuthResponse.AccessToken,
                tokenType = existingAuthResponse.TokenType,
                expiresAtUtc = existingAuthResponse.ExpiresAtUtc,
                role = existingAuthResponse.Role,
                userId = existingAuthResponse.UserId,
                name = existingAuthResponse.Name,
                email = existingAuthResponse.Email,
                shops = existingAuthResponse.Shops,
                storeId = existingRegistration.Id,
                storeName = existingRegistration.StoreName,
                storeCode = existingRegistration.StoreCode,
                status = existingRegistration.Status,
                ownerUserId = user.Id,
                membershipStatus = existingMembership.Status
            });
        }

        var code = await CreateStoreCodeAsync(cancellationToken);
        var store = new Store
        {
            Name = shopName,
            Code = code,
            StoreName = shopName,
            StoreCode = code,
            RegistrationIdempotencyKey = registrationKey,
            OwnerUserId = isNewUser ? null : user.Id,
            Address = shopAddress,
            MobileNumber = shopMobileNumber,
            Status = StoreStatus.Approved,
            AllowShopCodeJoining = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        _context.Stores.Add(store);
        await _context.SaveChangesAsync(cancellationToken);

        if (isNewUser)
        {
            user.StoreId = store.Id;
            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);

            store.OwnerUserId = user.Id;
            await _context.SaveChangesAsync(cancellationToken);
        }

        var ownerMembership = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                membership => membership.UserId == user.Id && membership.StoreId == store.Id,
                cancellationToken);
        if (ownerMembership is null)
        {
            ownerMembership = new StoreMembership
            {
                UserId = user.Id,
                StoreId = store.Id,
                Role = StoreRole.ShopOwner,
                Status = MembershipStatus.Active,
                CreatedAt = DateTime.UtcNow
            };
            _context.StoreMemberships.Add(ownerMembership);
            await _context.SaveChangesAsync(cancellationToken);
        }
        else if (store.OwnerUserId == user.Id &&
                 ownerMembership.Role != StoreRole.ShopOwner)
        {
            ownerMembership.Role = StoreRole.ShopOwner;
            await _context.SaveChangesAsync(cancellationToken);
        }
        _context.AdminAuditLogs.Add(new AdminAuditLog
        {
            ActorUserId = AdminAuditLog.SystemActorUserId,
            Action = "shop.auto_approved",
            TargetType = "shop",
            TargetId = store.Id,
            Reason = "Automatically approved during shop registration.",
            CreatedAtUtc = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var authResponse = await _authTokenService.CreateAsync(user, cancellationToken);
        return Ok(new
        {
            token = authResponse.Token,
            accessToken = authResponse.AccessToken,
            tokenType = authResponse.TokenType,
            expiresAtUtc = authResponse.ExpiresAtUtc,
            role = authResponse.Role,
            userId = authResponse.UserId,
            name = authResponse.Name,
            email = authResponse.Email,
            shops = authResponse.Shops,
            storeId = store.Id,
            storeName = store.StoreName,
            storeCode = store.StoreCode,
            status = store.Status,
            ownerUserId = user.Id,
            membershipStatus = ownerMembership.Status
        });
    }

    [AllowAnonymous]
    [HttpPost("{storeId:int}/setup-approve")]
    public async Task<IActionResult> SetupApprove(
        int storeId,
        [FromHeader(Name = "X-Shop-Setup-Key")] string? setupKey,
        CancellationToken cancellationToken)
    {
        var configuredKey =
            Environment.GetEnvironmentVariable("SHOP_SETUP_API_KEY") ??
            _configuration["ShopSetup:ApiKey"];

        if (string.IsNullOrWhiteSpace(configuredKey) ||
            string.IsNullOrWhiteSpace(setupKey) ||
            !CryptographicEquals(setupKey, configuredKey))
        {
            return Unauthorized(new { message = "Invalid shop setup key." });
        }

        var store = await _context.Stores.FirstOrDefaultAsync(
            item => item.Id == storeId,
            cancellationToken);
        if (store is null)
        {
            return NotFound(new { message = "Shop was not found." });
        }

        store.Status = StoreStatus.Approved;
        var ownerMemberships = new List<StoreMembership>();
        if (store.OwnerUserId is int actualOwnerUserId)
        {
            ownerMemberships = await _context.StoreMemberships
                .IgnoreQueryFilters()
                .Where(membership =>
                    membership.StoreId == storeId &&
                    membership.UserId == actualOwnerUserId)
                .ToListAsync(cancellationToken);
            if (ownerMemberships.Count == 0)
            {
                var ownerMembership = new StoreMembership
                {
                    UserId = actualOwnerUserId,
                    StoreId = storeId,
                    Role = StoreRole.ShopOwner,
                    Status = MembershipStatus.Active,
                    CreatedAt = DateTime.UtcNow
                };
                ownerMemberships.Add(ownerMembership);
                _context.StoreMemberships.Add(ownerMembership);
            }
        }
        foreach (var membership in ownerMemberships)
        {
            membership.Role = StoreRole.ShopOwner;
            membership.Status = MembershipStatus.Active;
        }
        await _context.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            storeId = store.Id,
            storeName = store.StoreName,
            status = store.Status,
            ownerMembershipsActivated = ownerMemberships.Count
        });
    }

    [Authorize]
    [HttpGet("my")]
    public async Task<IActionResult> MyShops(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid user is required." });
        }

        return Ok(await _authTokenService.GetAccessibleShopsAsync(
            userId,
            cancellationToken));
    }

    [Authorize]
    [HttpGet("registration-status")]
    public async Task<IActionResult> RegistrationStatus(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid user is required." });
        }

        var registrations = await _context.Stores
            .AsNoTracking()
            .Where(store => store.OwnerUserId == userId)
            .OrderByDescending(store => store.CreatedAtUtc)
            .Select(store => new
            {
                storeId = store.Id,
                storeName = store.StoreName,
                storeCode = store.StoreCode,
                status = store.Status,
                membershipStatus = _context.StoreMemberships
                    .Where(membership =>
                        membership.UserId == userId &&
                        membership.StoreId == store.Id)
                    .Select(membership => membership.Status)
                    .FirstOrDefault(),
                store.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return Ok(registrations);
    }

    [Authorize]
    [HttpGet("search")]
    public async Task<IActionResult> Search(
        [FromQuery] string? name,
        CancellationToken cancellationToken)
    {
        var query = _context.Stores
            .AsNoTracking()
            .Where(store => store.Status == StoreStatus.Approved);

        if (!string.IsNullOrWhiteSpace(name))
        {
            var search = name.Trim();
            query = query.Where(store =>
                store.StoreName.ToLower().Contains(search.ToLower()));
        }

        return Ok(await query
            .Select(store => new
            {
                storeId = store.Id,
                storeName = store.StoreName,
                storeCode = store.StoreCode,
                storeStatus = store.Status,
                address = store.Address,
                mobileNumber = store.MobileNumber
            })
            .OrderBy(store => store.storeName)
            .ToListAsync(cancellationToken));
    }

    [Authorize]
    [HttpGet("{storeId:int}")]
    public async Task<IActionResult> Details(
        int storeId,
        CancellationToken cancellationToken)
    {
        var store = await _context.Stores
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == storeId, cancellationToken);
        if (store is null)
        {
            return NotFound(new { message = "Shop was not found." });
        }
        if (store.Status != StoreStatus.Approved)
        {
            if (!TryGetUserId(out var userId) ||
                store.OwnerUserId != userId)
            {
                return NotFound(new { message = "Shop was not found." });
            }
        }

        return Ok(new
        {
            storeId = store.Id,
            storeName = store.StoreName,
            storeCode = store.StoreCode,
            address = store.Address,
            mobileNumber = store.MobileNumber,
            status = store.Status,
            allowShopCodeJoining = store.AllowShopCodeJoining
        });
    }

    [Authorize]
    [HttpPost("{storeId:int}/join-request")]
    public async Task<IActionResult> JoinRequest(
        int storeId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid user is required." });
        }

        return await CreateJoinRequestAsync(storeId, userId, cancellationToken);
    }

    [Authorize]
    [HttpPost("{storeId:int}/join")]
    public async Task<IActionResult> Join(
        int storeId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid user is required." });
        }

        return await CreateJoinRequestAsync(storeId, userId, cancellationToken);
    }

    [Authorize]
    [HttpPost("join-by-code")]
    public async Task<IActionResult> JoinByCode(
        [FromBody] JoinStoreByCodeDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid user is required." });
        }

        var code = request.StoreCode.Trim();
        var store = await _context.Stores
            .FirstOrDefaultAsync(item => item.StoreCode == code || item.Code == code, cancellationToken);
        if (store is null)
        {
            return NotFound(new { message = "Shop code was not found." });
        }
        if (store.Status != StoreStatus.Approved)
        {
            return Conflict(new { message = "The shop is not approved.", status = store.Status });
        }
        if (!store.AllowShopCodeJoining)
        {
            return Conflict(new { message = "Shop code joining is disabled." });
        }

        return await CreateJoinRequestAsync(store.Id, userId, cancellationToken);
    }

    [Authorize]
    [HttpGet("join-requests/my")]
    public async Task<IActionResult> MyJoinRequests(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid user is required." });
        }

        var requests = await _context.StoreJoinRequests
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(request => request.UserId == userId)
            .Include(request => request.Store)
            .Select(request => new
            {
                request.Id,
                request.StoreId,
                storeName = request.Store.StoreName,
                request.Status,
                request.CreatedAt,
                request.UpdatedAt
            })
            .OrderByDescending(request => request.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(requests);
    }

    private async Task<string> CreateStoreCodeAsync(CancellationToken cancellationToken)
    {
        string code;
        do
        {
            code = $"DS-{Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4))}";
        }
        while (await _context.Stores.AnyAsync(store =>
            store.StoreCode == code || store.Code == code, cancellationToken));
        return code;
    }

    private static string CreateRegistrationKey(
        int userId,
        string? idempotencyKey,
        string shopName,
        string shopAddress,
        string shopMobileNumber)
    {
        var keySource = string.IsNullOrWhiteSpace(idempotencyKey)
            ? $"registration|{userId}|{shopName}|{shopAddress}|{shopMobileNumber}"
            : $"registration|{userId}|{idempotencyKey.Trim()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(keySource)));
    }

    private async Task<IActionResult> CreateJoinRequestAsync(
        int storeId,
        int userId,
        CancellationToken cancellationToken)
    {
        var store = await _context.Stores
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == storeId, cancellationToken);
        if (store is null)
        {
            return NotFound(new { message = "Shop was not found." });
        }

        if (store.Status != StoreStatus.Approved)
        {
            return Conflict(new { message = "The shop is not approved.", status = store.Status });
        }

        var membership = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.UserId == userId && item.StoreId == store.Id,
                cancellationToken);
        if (membership is not null)
        {
            return Conflict(new
            {
                message = membership.Status == MembershipStatus.Blocked
                    ? "Your membership in this shop is blocked."
                    : "An active or pending membership already exists.",
                status = membership.Status
            });
        }

        var pendingRequest = await _context.StoreJoinRequests
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                request =>
                    request.UserId == userId &&
                    request.StoreId == store.Id,
                cancellationToken);
        if (pendingRequest is not null)
        {
            return Conflict(new
            {
                message = "A join request already exists for this shop.",
                requestId = pendingRequest.Id,
                status = pendingRequest.Status
            });
        }

        var joinRequest = new StoreJoinRequest
        {
            UserId = userId,
            StoreId = store.Id,
            Status = JoinRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);
        _context.StoreJoinRequests.Add(joinRequest);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_StoreJoinRequests_UserId_StoreId"
            })
        {
            await transaction.RollbackAsync(cancellationToken);
            _context.Entry(joinRequest).State = EntityState.Detached;
            var existingRequest = await _context.StoreJoinRequests
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    request =>
                        request.UserId == userId &&
                        request.StoreId == store.Id,
                    cancellationToken);
            if (existingRequest is null)
            {
                throw;
            }

            return Conflict(new
            {
                message = "A pending join request already exists.",
                requestId = existingRequest.Id
            });
        }

        var shopManagers = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .Where(item =>
                item.StoreId == store.Id &&
                item.Status == MembershipStatus.Active &&
                (item.Role == StoreRole.ShopOwner || item.Role == StoreRole.Admin))
            .Select(item => item.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        foreach (var shopManagerId in shopManagers)
        {
            await _notificationEvents.CreateAsync(
                shopManagerId,
                $"A customer requested to join {store.StoreName}.",
                $"shop-join-request:{joinRequest.Id}:created:{shopManagerId}",
                cancellationToken,
                notificationType: "shop_join_request",
                requestId: joinRequest.Id,
                title: "New shop join request",
                storeId: store.Id);
        }

        await transaction.CommitAsync(cancellationToken);

        return CreatedAtAction(
            nameof(MyJoinRequests),
            new
            {
                requestId = joinRequest.Id,
                storeId = store.Id,
                status = joinRequest.Status
            });
    }

    private bool TryGetUserId(out int userId)
    {
        var claim =
            User.FindFirst("UserId") ??
            User.FindFirst(ClaimTypes.NameIdentifier);
        return int.TryParse(claim?.Value, out userId) && userId > 0;
    }

    private static bool CryptographicEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}

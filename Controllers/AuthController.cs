using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly StoreContext _storeContext;
    private readonly AuthTokenService _authTokenService;

    public AuthController(
        AppDbContext context,
        StoreContext storeContext,
        AuthTokenService authTokenService)
    {
        _context = context;
        _storeContext = storeContext;
        _authTokenService = authTokenService;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokenResponse>> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        if (Encoding.UTF8.GetByteCount(request.Password) > 72)
        {
            return BadRequest(new { message = "Password must not exceed 72 UTF-8 bytes." });
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _context.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.Email.ToLower() == email,
                cancellationToken);

        if (user is null ||
            !UserPasswordVerifier.Verify(user, request.Password, out var needsRehash))
        {
            return Unauthorized(new { message = "Invalid email or password." });
        }

        if (!user.IsActive)
        {
            return Unauthorized(new { message = "This account is inactive." });
        }

        if (needsRehash)
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
            user.Password = user.PasswordHash;
            await _context.SaveChangesAsync(cancellationToken);
        }
        return Ok(await _authTokenService.CreateAsync(user, cancellationToken));
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthTokenResponse>> Register(
        [FromBody] RegisterRequestDto request,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var storeName = string.IsNullOrWhiteSpace(request.StoreName)
            ? $"{name}'s Shop"
            : request.StoreName.Trim();
        var phoneNumber = CustomerPhoneNormalizer.Normalize(request.PhoneNumber);

        if (name.Length == 0 ||
            storeName.Length is 0 or > 150 ||
            Encoding.UTF8.GetByteCount(request.Password) > 72 ||
            (!string.IsNullOrWhiteSpace(request.PhoneNumber) && phoneNumber is null))
        {
            return BadRequest(new
            {
                message = "Provide a valid name, shop name, optional phone number, and password of at most 72 UTF-8 bytes."
            });
        }

        var emailAlreadyRegistered = await _context.Users
            .IgnoreQueryFilters()
            .AnyAsync(user => user.Email.ToLower() == email, cancellationToken);

        if (emailAlreadyRegistered)
        {
            return Conflict(new { message = "An account with this email already exists." });
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        var storeCode = await CreateStoreCodeAsync(cancellationToken);
        var store = new Store
        {
            Name = storeName,
            Code = storeCode,
            StoreName = storeName,
            StoreCode = storeCode,
            Address = string.Empty,
            MobileNumber = phoneNumber,
            Status = StoreStatus.Approved,
            CreatedAtUtc = DateTime.UtcNow
        };
        _context.Stores.Add(store);
        await _context.SaveChangesAsync(cancellationToken);

        _storeContext.StoreId = store.Id;
        var user = new User
        {
            StoreId = store.Id,
            Name = name,
            Email = email,
            Mobile = phoneNumber,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
            PhoneNumber = phoneNumber,
            Role = "Admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync(cancellationToken);
        store.OwnerUserId = user.Id;
        _context.StoreMemberships.Add(new StoreMembership
        {
            UserId = user.Id,
            StoreId = store.Id,
            Role = StoreRole.ShopOwner,
            Status = MembershipStatus.Active,
            CreatedAt = DateTime.UtcNow
        });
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

        return Ok(await _authTokenService.CreateAsync(user, cancellationToken));
    }

    [AllowAnonymous]
    [HttpPost("register-customer")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthTokenResponse>> RegisterCustomer(
        [FromBody] RegisterCustomerRequestDto request,
        CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var phoneNumber = CustomerPhoneNormalizer.Normalize(request.PhoneNumber);

        if (name.Length == 0 ||
            Encoding.UTF8.GetByteCount(request.Password) > 72 ||
            (!string.IsNullOrWhiteSpace(request.PhoneNumber) &&
             phoneNumber is null))
        {
            return BadRequest(new
            {
                message = "Provide a valid name, optional phone number, and password of at most 72 UTF-8 bytes."
            });
        }

        var emailAlreadyRegistered = await _context.Users
            .IgnoreQueryFilters()
            .AnyAsync(user => user.Email.ToLower() == email, cancellationToken);

        if (emailAlreadyRegistered)
        {
            return Conflict(new { message = "An account with this email already exists." });
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        var user = new User
        {
            Name = name,
            Email = email,
            Mobile = phoneNumber,
            PasswordHash = passwordHash,
            Password = passwordHash,
            PhoneNumber = phoneNumber,
            Role = "User",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync(cancellationToken);

        var authResponse = await _authTokenService.CreateAsync(
            user,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Ok(authResponse);
    }

    private async Task<string> CreateStoreCodeAsync(CancellationToken cancellationToken)
    {
        string code;
        do
        {
            code = $"DS-{Convert.ToHexString(RandomNumberGenerator.GetBytes(4))}";
        }
        while (await _context.Stores.AnyAsync(store => store.Code == code, cancellationToken));

        return code;
    }

}

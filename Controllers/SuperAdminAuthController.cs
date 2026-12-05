using System.Data;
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
[Route("api/super-admin/auth")]
public sealed class SuperAdminAuthController : ControllerBase
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";
    private const string BootstrapUnavailableMessage =
        "Platform admin bootstrap registration is unavailable.";
    private const string BootstrapKeyHeader = "X-Platform-Admin-Bootstrap-Key";

    private readonly AppDbContext _context;
    private readonly AuthTokenService _authTokenService;
    private readonly IConfiguration _configuration;

    public SuperAdminAuthController(
        AppDbContext context,
        AuthTokenService authTokenService,
        IConfiguration configuration)
    {
        _context = context;
        _authTokenService = authTokenService;
        _configuration = configuration;
    }

    [AllowAnonymous]
    [HttpPost("register")]
    [ProducesResponseType<AuthTokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthTokenResponse>> Register(
        [FromBody] PlatformAdminBootstrapRequestDto request,
        CancellationToken cancellationToken)
    {
        var configuredKey =
            Environment.GetEnvironmentVariable("PLATFORM_ADMIN_BOOTSTRAP_KEY") ??
            _configuration["PlatformAdmin:BootstrapKey"];
        var providedKey = Request.Headers[BootstrapKeyHeader].ToString();

        if (!SecretsMatch(configuredKey, providedKey))
        {
            return Unauthorized(new { message = BootstrapUnavailableMessage });
        }

        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new
            {
                message = "Provide a valid name, email, and password."
            });
        }

        var name = request.Name.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        if (name.Length > 100 ||
            !new System.ComponentModel.DataAnnotations.EmailAddressAttribute()
                .IsValid(email) ||
            Encoding.UTF8.GetByteCount(request.Password) > 72)
        {
            return BadRequest(new
            {
                message = "Provide a valid name and email, and a password of at most 72 UTF-8 bytes."
            });
        }

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        User user;
        try
        {
            await using var transaction = await _context.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

            var platformAdminExists = await _context.Users
                .IgnoreQueryFilters()
                .AnyAsync(
                    existing => existing.Role == GlobalUserRole.PlatformAdmin,
                    cancellationToken);

            var emailAlreadyRegistered = await _context.Users
                .IgnoreQueryFilters()
                .AnyAsync(
                    existing => existing.Email.ToLower() == email,
                    cancellationToken);

            if (platformAdminExists || emailAlreadyRegistered)
            {
                return Conflict(new { message = BootstrapUnavailableMessage });
            }

            user = new User
            {
                Name = name,
                Email = email,
                PasswordHash = passwordHash,
                Password = passwordHash,
                Role = GlobalUserRole.PlatformAdmin,
                IsActive = true,
                StoreId = null,
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (IsBootstrapConflict(exception))
        {
            return Conflict(new { message = BootstrapUnavailableMessage });
        }

        return Ok(await _authTokenService.CreateAsync(user, cancellationToken));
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
            return BadRequest(new
            {
                message = "Password must not exceed 72 UTF-8 bytes."
            });
        }

        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _context.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.Email.ToLower() == email,
                cancellationToken);

        if (user is null ||
            !UserPasswordVerifier.Verify(user, request.Password, out var needsRehash) ||
            !user.IsActive ||
            user.Role != GlobalUserRole.PlatformAdmin)
        {
            return Unauthorized(new { message = InvalidCredentialsMessage });
        }

        if (needsRehash)
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
            user.Password = user.PasswordHash;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return Ok(await _authTokenService.CreateAsync(user, cancellationToken));
    }

    private static bool SecretsMatch(string? configuredKey, string? providedKey)
    {
        if (string.IsNullOrEmpty(configuredKey) || string.IsNullOrEmpty(providedKey))
        {
            return false;
        }

        var configuredDigest = SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey));
        var providedDigest = SHA256.HashData(Encoding.UTF8.GetBytes(providedKey));
        return CryptographicOperations.FixedTimeEquals(
            configuredDigest,
            providedDigest);
    }

    private static bool IsBootstrapConflict(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgresException &&
                postgresException.SqlState is "23505" or "40001" or "40P01")
            {
                return true;
            }
        }

        return false;
    }
}

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;

namespace ShopAPI.Services;

public sealed class AuthTokenService
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;

    public AuthTokenService(AppDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<AuthTokenResponse> CreateAsync(
        User user,
        CancellationToken cancellationToken)
    {
        var signingKey =
            Environment.GetEnvironmentVariable("JWT_SIGNING_KEY") ??
            _configuration["Jwt:Key"];

        if (string.IsNullOrWhiteSpace(signingKey) ||
            Encoding.UTF8.GetByteCount(signingKey) < 32)
        {
            throw new InvalidOperationException(
                "JWT_SIGNING_KEY must be configured as a secret of at least 32 bytes.");
        }

        var expiresAtUtc = DateTimeOffset.UtcNow.AddHours(2);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims:
            [
                new Claim("UserId", user.Id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Email, user.Email),
                .. (user.Role == GlobalUserRole.PlatformAdmin
                    ? [new Claim(ClaimTypes.Role, GlobalUserRole.PlatformAdmin)]
                    : Array.Empty<Claim>())
            ],
            expires: expiresAtUtc.UtcDateTime,
            signingCredentials: credentials);

        var serializedToken = new JwtSecurityTokenHandler().WriteToken(token);
        var shops = await GetAccessibleShopsAsync(user.Id, cancellationToken);

        var primaryShop = shops.FirstOrDefault(
            shop => shop.MembershipStatus == MembershipStatus.Active &&
                    shop.StoreStatus == StoreStatus.Approved);

        return new AuthTokenResponse(
            serializedToken,
            serializedToken,
            "Bearer",
            "GlobalUser",
            expiresAtUtc,
            primaryShop?.StoreId ?? 0,
            primaryShop?.StoreCode ?? string.Empty,
            primaryShop?.StoreName ?? string.Empty,
            user.Id,
            user.Name,
            user.Email,
            shops);
    }

    public async Task<IReadOnlyList<AccessibleShopDto>> GetAccessibleShopsAsync(
        int userId,
        CancellationToken cancellationToken)
    {
        var memberships = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .Where(membership => membership.UserId == userId)
            .Include(membership => membership.Store)
            .ToListAsync(cancellationToken);

        var changed = false;
        foreach (var membership in memberships)
        {
            if (membership.Store.OwnerUserId == userId &&
                membership.Role != StoreRole.ShopOwner)
            {
                membership.Role = StoreRole.ShopOwner;
                changed = true;
            }
        }

        if (changed)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return memberships
            .Select(membership => new AccessibleShopDto(
                membership.StoreId,
                !string.IsNullOrWhiteSpace(membership.Store.StoreName)
                    ? membership.Store.StoreName
                    : membership.Store.Name,
                !string.IsNullOrWhiteSpace(membership.Store.StoreCode)
                    ? membership.Store.StoreCode
                    : membership.Store.Code,
                membership.Role,
                membership.Status,
                membership.Store.Status))
            .ToList();
    }
}

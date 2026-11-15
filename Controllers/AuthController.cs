using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;

namespace ShopAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;

        public AuthController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        [HttpPost("register")]
        [HttpPost("register/user")]
        public async Task<IActionResult> Register(
            [FromBody] RegisterRequestDto request,
            CancellationToken cancellationToken)
        {
            if (Encoding.UTF8.GetByteCount(request.Password) > 72)
            {
                return BadRequest(new { message = "Password must be at most 72 UTF-8 bytes." });
            }

            var email = request.Email.Trim().ToLowerInvariant();
            var emailExists = await _context.Users
                .AnyAsync(user => user.Email.ToLower() == email, cancellationToken);

            if (emailExists)
            {
                return Conflict(new { message = "An account with this email already exists." });
            }

            var user = new User
            {
                Name = email.Split('@')[0],
                Email = email,
                Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = "User"
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);

            return StatusCode(StatusCodes.Status201Created, new
            {
                message = "Registration successful.",
                user = new { user.Id, user.Name, user.Email, user.Role, user.ShopName }
            });
        }

        [HttpPost("register/admin")]
        public async Task<IActionResult> RegisterAdmin(
            [FromBody] AdminRegisterRequestDto request,
            [FromHeader(Name = "X-Admin-Registration-Key")] string? registrationKey,
            CancellationToken cancellationToken)
        {
            var expectedKey = _configuration["ADMIN_REGISTRATION_KEY"];
            if (string.IsNullOrWhiteSpace(expectedKey) || Encoding.UTF8.GetByteCount(expectedKey) < 32)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { message = "Admin registration is not configured." });
            }

            var expectedKeyBytes = Encoding.UTF8.GetBytes(expectedKey);
            var suppliedKeyBytes = Encoding.UTF8.GetBytes(registrationKey ?? string.Empty);
            if (!CryptographicOperations.FixedTimeEquals(expectedKeyBytes, suppliedKeyBytes))
            {
                return Unauthorized(new { message = "Invalid admin registration key." });
            }

            if (Encoding.UTF8.GetByteCount(request.Password) > 72)
            {
                return BadRequest(new { message = "Password must be at most 72 UTF-8 bytes." });
            }

            if (await _context.Users.AnyAsync(user => user.Role == "Admin", cancellationToken))
            {
                return Conflict(new { message = "An admin account has already been registered." });
            }

            var email = request.Email.Trim().ToLowerInvariant();
            var emailExists = await _context.Users
                .AnyAsync(user => user.Email.ToLower() == email, cancellationToken);

            if (emailExists)
            {
                return Conflict(new { message = "An account with this email already exists." });
            }

            var shopName = request.ShopName.Trim();
            var admin = new User
            {
                Name = shopName,
                ShopName = shopName,
                Email = email,
                Password = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = "Admin"
            };

            _context.Users.Add(admin);
            await _context.SaveChangesAsync(cancellationToken);

            return StatusCode(StatusCodes.Status201Created, new
            {
                message = "Admin registration successful.",
                user = new { admin.Id, admin.Name, admin.Email, admin.Role, admin.ShopName }
            });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(
            [FromBody] LoginRequestDto request,
            CancellationToken cancellationToken)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await _context.Users
                .FirstOrDefaultAsync(item => item.Email.ToLower() == email, cancellationToken);

            if (user is null || !VerifyPassword(user.Password, request.Password))
            {
                return Unauthorized(new { message = "Invalid email or password." });
            }

            if (!user.Password.StartsWith("$2", StringComparison.Ordinal))
            {
                user.Password = BCrypt.Net.BCrypt.HashPassword(request.Password);
                await _context.SaveChangesAsync(cancellationToken);
            }

            var signingKey = _configuration["JWT_SIGNING_KEY"]
                ?? _configuration["Jwt:Key"]
                ?? "DevelopmentJwtSigningKey_32chars_1234567890";

            if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "JWT signing key is not configured correctly." });
            }

            var expiresAt = DateTime.UtcNow.AddHours(2);
            var claims = new[]
            {
                new Claim("UserId", user.Id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role)
            };

            var credentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                claims: claims,
                expires: expiresAt,
                signingCredentials: credentials);

            return Ok(new
            {
                token = new JwtSecurityTokenHandler().WriteToken(token),
                tokenType = "Bearer",
                expiresAt,
                user = new { user.Id, user.Name, user.Email, user.Role, user.ShopName }
            });
        }

        private static bool VerifyPassword(string storedPassword, string suppliedPassword)
        {
            if (storedPassword.StartsWith("$2", StringComparison.Ordinal))
            {
                return BCrypt.Net.BCrypt.Verify(suppliedPassword, storedPassword);
            }

            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(storedPassword),
                Encoding.UTF8.GetBytes(suppliedPassword));
        }
    }
}
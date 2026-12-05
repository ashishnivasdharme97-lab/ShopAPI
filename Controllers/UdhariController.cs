using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs;

namespace ShopAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "User,Admin")]
    public sealed class UdhariController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UdhariController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("my")]
        public async Task<IActionResult> GetMyUdhari(CancellationToken cancellationToken)
        {
            if (!TryGetUserId(out var userId))
            {
                return Unauthorized(new { message = "A valid authenticated user is required." });
            }

            var entries = await _context.Udharis
                .AsNoTracking()
                .Where(entry => entry.UserId == userId)
                .OrderByDescending(entry => entry.CreatedAt)
                .Select(entry => new UdhariResponseDto(
                    entry.Id,
                    entry.UserId,
                    entry.SaleId,
                    entry.BillNo,
                    entry.CustomerName,
                    entry.TotalAmount,
                    entry.PaidAmount,
                    entry.RemainingAmount,
                    entry.DueDate,
                    entry.CreatedAt))
                .ToListAsync(cancellationToken);

            return Ok(entries);
        }

        private bool TryGetUserId(out int userId)
        {
            var userIdClaim =
                User.FindFirst("UserId") ??
                User.FindFirst(ClaimTypes.NameIdentifier) ??
                User.FindFirst("sub");

            return int.TryParse(userIdClaim?.Value, out userId) && userId > 0;
        }
    }
}

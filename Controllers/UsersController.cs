using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.DTOs;

namespace ShopAPI.Controllers
{
    [ApiController]
    [Route("api/users")]
    [Authorize(Roles = "Admin")]
    public sealed class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UsersController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<UserListItemResponseDto>>> GetRegisteredUsers(
            CancellationToken cancellationToken)
        {
            var users = await _context.Users
                .AsNoTracking()
                .Where(user => user.Role == "User")
                .OrderBy(user => user.Name)
                .ThenBy(user => user.Id)
                .Select(user => new UserListItemResponseDto(
                    user.Id,
                    user.Name,
                    user.Email,
                    user.ShopName))
                .ToListAsync(cancellationToken);

            return Ok(users);
        }
    }
}

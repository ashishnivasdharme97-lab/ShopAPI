
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.Models;
using ShopAPI.DTOs;


[ApiController]
[Route("api/[controller]")]
public class PendingController : ControllerBase
{
    private readonly AppDbContext _context;

    public PendingController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost]
    public async Task<IActionResult> AddPending(CreatePendingDto dto)
    {
        var pending = new Pending
        {
            CustomerName = dto.CustomerName,
            Amount = dto.Amount,
            Reason = dto.Reason,
            CreatedAt = DateTime.UtcNow,
            Status = "Pending"
        };

        _context.Pendings.Add(pending);

        await _context.SaveChangesAsync();

        return Ok();
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<IActionResult> GetPendingForAdmin(CancellationToken cancellationToken)
    {
        var pendings = await _context.Pendings
            .Where(pending => pending.Status == "Pending")
            .OrderByDescending(pending => pending.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(pendings);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("admin/customer/{customerName}")]
    public async Task<IActionResult> GetPendingForCustomer(
        string customerName,
        CancellationToken cancellationToken)
    {
        var pendings = await _context.Pendings
            .Where(pending => pending.Status == "Pending" && pending.CustomerName == customerName)
            .OrderByDescending(pending => pending.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(pendings);
    }
}
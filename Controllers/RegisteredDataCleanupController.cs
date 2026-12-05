using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopAPI.DTOs;
using ShopAPI.Services;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/admin/registered-data")]
[Authorize(Roles = "Admin")]
public sealed class RegisteredDataCleanupController : ControllerBase
{
    private const string ConfirmationText = "DELETE ALL SHOPS AND CUSTOMERS";
    private readonly RegisteredDataCleanupService _cleanupService;
    private readonly ILogger<RegisteredDataCleanupController> _logger;

    public RegisteredDataCleanupController(
        RegisteredDataCleanupService cleanupService,
        ILogger<RegisteredDataCleanupController> logger)
    {
        _cleanupService = cleanupService;
        _logger = logger;
    }

    [HttpDelete]
    [ProducesResponseType<RegisteredDataCleanupResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RegisteredDataCleanupResponseDto>> DeleteAll(
        [FromBody] RegisteredDataCleanupRequestDto request,
        [FromHeader(Name = "X-Data-Cleanup-Key")] string? cleanupKey,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(
                request.Confirmation,
                ConfirmationText,
                StringComparison.Ordinal))
        {
            return BadRequest(new
            {
                message = $"Confirmation must exactly match: {ConfirmationText}"
            });
        }

        var configuredKey = Environment.GetEnvironmentVariable("DATA_CLEANUP_API_KEY");
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new { message = "Data cleanup is disabled until DATA_CLEANUP_API_KEY is configured." });
        }

        if (!IsValidCleanupKey(cleanupKey, configuredKey))
        {
            return Unauthorized(new { message = "Invalid data cleanup key." });
        }

        var result = await _cleanupService.DeleteAllAsync(cancellationToken);
        _logger.LogWarning(
            "Registered shop/customer data cleanup completed by user {UserId}. Deleted {ShopCount} shops and {AccountCount} related accounts.",
            User.FindFirst("UserId")?.Value,
            result.Shops,
            result.CustomerAndShopAccounts);

        return Ok(result);
    }

    private static bool IsValidCleanupKey(string? suppliedKey, string configuredKey)
    {
        if (string.IsNullOrWhiteSpace(suppliedKey))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(suppliedKey),
            Encoding.UTF8.GetBytes(configuredKey));
    }
}

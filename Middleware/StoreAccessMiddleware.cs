using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using ShopAPI.Data;
using ShopAPI.Models;

namespace ShopAPI.Middleware;

public sealed class StoreAccessMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<StoreAccessMiddleware> _logger;

    public StoreAccessMiddleware(
        RequestDelegate next,
        ILogger<StoreAccessMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        AppDbContext db,
        StoreContext storeContext)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/auth"))
        {
            await _next(context);
            return;
        }

        var userIdValue =
            context.User.FindFirst("UserId")?.Value ??
            context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!int.TryParse(userIdValue, out var userId) || userId <= 0)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "A valid global user is required."
            });
            return;
        }

        var user = await db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == userId, context.RequestAborted);

        if (user is null && IsGlobalProfileRequest(context.Request))
        {
            await _next(context);
            return;
        }

        if (user is null || !user.IsActive)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "This account is inactive or no longer exists."
            });
            return;
        }

        if (IsStoreNeutralRequest(context.Request))
        {
            await _next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue("X-Store-Id", out var storeHeader) ||
            !int.TryParse(storeHeader.ToString(), out var storeId) ||
            storeId <= 0)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "X-Store-Id is required."
            });
            return;
        }

        var store = await db.Stores
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == storeId, context.RequestAborted);

        if (store is null)
        {
            _logger.LogWarning(
                "API request rejected: store {StoreId} was not found for {Method} {Path}.",
                storeId,
                context.Request.Method,
                context.Request.Path);

            var problem = new ProblemDetails
            {
                Type = "https://shopapi/problems/store-not-found",
                Title = "Store not found",
                Status = StatusCodes.Status404NotFound,
                Detail = "The selected store was not found.",
                Instance = context.Request.Path
            };
            problem.Extensions["code"] = "store_not_found";
            problem.Extensions["resource"] = "store";
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(problem, context.RequestAborted);
            return;
        }

        var membership = await db.StoreMemberships
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                item => item.UserId == userId && item.StoreId == storeId,
                context.RequestAborted);

        if (membership is null)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "You are not a member of this shop."
            });
            return;
        }

        if (membership.Status == MembershipStatus.Blocked)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "Your shop membership is blocked."
            });
            return;
        }

        if (membership.Status != MembershipStatus.Active)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "Your shop membership is not active."
            });
            return;
        }

        if (store.Status != StoreStatus.Approved)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                message = "This shop is not approved for use.",
                status = store.Status
            });
            return;
        }

        var identity = (ClaimsIdentity)context.User.Identity!;
        foreach (var claim in identity.FindAll(ClaimTypes.Role).ToList())
        {
            identity.RemoveClaim(claim);
        }
        foreach (var claim in identity.FindAll("StoreId").ToList())
        {
            identity.RemoveClaim(claim);
        }
        foreach (var claim in identity.FindAll("StoreRole").ToList())
        {
            identity.RemoveClaim(claim);
        }

        identity.AddClaim(new Claim("StoreId", storeId.ToString()));
        identity.AddClaim(new Claim("StoreRole", membership.Role));
        identity.AddClaim(new Claim(ClaimTypes.Role, membership.Role));

        if (membership.Role is StoreRole.ShopOwner or StoreRole.Admin)
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, "Admin"));
            identity.AddClaim(new Claim(ClaimTypes.Role, "User"));
        }
        else
        {
            identity.AddClaim(new Claim(ClaimTypes.Role, "User"));
        }

        storeContext.StoreId = storeId;
        await _next(context);
    }

    private static bool IsStoreNeutralRequest(HttpRequest request)
    {
        var path = request.Path;

        if (path.StartsWithSegments("/api/super-admin"))
        {
            return true;
        }

        if (string.Equals(path.Value, "/api/stores/my", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(path.Value, "/api/stores/search", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(path.Value, "/api/stores/join-by-code", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(path.Value, "/api/stores/join-requests/my", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(path.Value, "/api/stores/registration-status", StringComparison.OrdinalIgnoreCase) ||
            IsGlobalProfileRequest(request))
        {
            return true;
        }

        if (request.Method == HttpMethods.Post &&
            string.Equals(path.Value, "/api/stores/register", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var segments = path.Value?
            .Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (request.Method == HttpMethods.Get &&
            segments is { Length: 3 } &&
            string.Equals(segments[0], "api", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[1], "stores", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(segments[2], out _))
        {
            return true;
        }

        if (request.Method == HttpMethods.Post &&
            segments is { Length: 4 } &&
            string.Equals(segments[0], "api", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(segments[1], "stores", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(segments[2], out _) &&
            string.Equals(segments[3], "setup-approve", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return request.Method == HttpMethods.Post &&
               path.StartsWithSegments("/api/stores") &&
               (path.Value?.EndsWith("/join", StringComparison.OrdinalIgnoreCase) == true ||
                path.Value?.EndsWith("/join-request", StringComparison.OrdinalIgnoreCase) == true);
    }

    private static bool IsGlobalProfileRequest(HttpRequest request)
    {
        return string.Equals(
            request.Path.Value,
            "/api/customers/me/profile",
            StringComparison.OrdinalIgnoreCase);
    }
}

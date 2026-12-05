using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace ShopAPI.Middleware;

public sealed class ApiRouteNotFoundMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ApiRouteNotFoundMiddleware> _logger;

    public ApiRouteNotFoundMiddleware(
        RequestDelegate next,
        ILogger<ApiRouteNotFoundMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api") ||
            context.GetEndpoint() is not null)
        {
            await _next(context);
            return;
        }

        _logger.LogWarning(
            "API route not found: {Method} {Path}.",
            context.Request.Method,
            context.Request.Path);

        var problem = new ProblemDetails
        {
            Type = "https://shopapi/problems/route-not-found",
            Title = "API route not found",
            Status = StatusCodes.Status404NotFound,
            Detail = $"No API route matches {context.Request.Method} {context.Request.Path}.",
            Instance = context.Request.Path
        };
        problem.Extensions["code"] = "route_not_found";

        context.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Response.ContentType = "application/problem+json";
        await JsonSerializer.SerializeAsync(
            context.Response.Body,
            problem,
            cancellationToken: context.RequestAborted);
    }
}

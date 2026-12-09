using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopAPI.Middleware;

namespace ShopAPI.Tests;

public sealed class FlutterWebCorsTests
{
    [Fact]
    public async Task ConfiguredProductionOriginPassesPreflightForApiControllerRoutes()
    {
        const string origin = "https://shop.example";
        await using var app = await CreateAppAsync("Production", origin);
        using var client = app.GetTestClient();

        foreach (var path in new[]
                 {
                     "/api/category",
                     "/api/product",
                     "/api/ProductRequest"
                 })
        {
            using var response = await SendPreflightAsync(client, path, origin);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(
                origin,
                Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
            Assert.Contains(
                "POST",
                GetHeaderValues(response, "Access-Control-Allow-Methods"),
                StringComparer.OrdinalIgnoreCase);
            var allowedHeaders = GetHeaderValues(
                response,
                "Access-Control-Allow-Headers");
            var allowedMethods = GetHeaderValues(
                response,
                "Access-Control-Allow-Methods");
            Assert.Contains("GET", allowedMethods, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("PUT", allowedMethods, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("DELETE", allowedMethods, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("authorization", allowedHeaders, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("content-type", allowedHeaders, StringComparer.OrdinalIgnoreCase);
            Assert.Contains("x-store-id", allowedHeaders, StringComparer.OrdinalIgnoreCase);
            Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        }
    }

    [Theory]
    [InlineData("http://localhost:51738")]
    [InlineData("http://127.0.0.1:62104")]
    public async Task DevelopmentAllowsLocalFlutterPortsNotPresentInConfiguration(string origin)
    {
        await using var app = await CreateAppAsync("Development", allowedOrigin: null);
        using var client = app.GetTestClient();

        using var response = await SendPreflightAsync(client, "/api/product", origin);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(
            origin,
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task ProductionDoesNotAllowUnconfiguredOrigins()
    {
        await using var app = await CreateAppAsync(
            "Production",
            allowedOrigin: "https://shop.example");
        using var client = app.GetTestClient();

        using var response = await SendPreflightAsync(
            client,
            "/api/product",
            "https://unconfigured.example");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static async Task<WebApplication> CreateAppAsync(
        string environmentName,
        string? allowedOrigin)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Environment.EnvironmentName = environmentName;

        var configuration = new Dictionary<string, string?>();
        if (allowedOrigin is not null)
        {
            configuration["Cors:AllowedOrigins:0"] = allowedOrigin;
        }

        builder.Configuration.AddInMemoryCollection(configuration);
        builder.Services.AddConfiguredFlutterWebCors(
            builder.Configuration,
            builder.Environment);
        builder.Services.AddAuthorization();

        var app = builder.Build();
        app.UseRouting();
        app.UseCors(FlutterWebCorsExtensions.PolicyName);
        app.UseMiddleware<ApiRouteNotFoundMiddleware>();
        app.UseAuthorization();

        foreach (var path in new[]
                 {
                     "/api/category",
                     "/api/product",
                     "/api/ProductRequest"
                 })
        {
            app.MapMethods(
                    path,
                    new[] { "GET", "POST", "PUT", "DELETE" },
                    () => Results.Ok())
                .RequireAuthorization();
        }

        await app.StartAsync();
        return app;
    }

    private static Task<HttpResponseMessage> SendPreflightAsync(
        HttpClient client,
        string path,
        string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add(
            "Access-Control-Request-Headers",
            "authorization,content-type,x-store-id");
        return client.SendAsync(request);
    }

    private static string[] GetHeaderValues(
        HttpResponseMessage response,
        string headerName)
    {
        return response.Headers.GetValues(headerName)
            .SelectMany(value => value.Split(',', StringSplitOptions.TrimEntries))
            .ToArray();
    }
}

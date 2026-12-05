using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ShopAPI.Controllers;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class SuperAdminAuthControllerTests
{
    [Fact]
    public async Task BootstrapCreatesActivePlatformAdminAndAllowsLogin()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var controller = CreateController(context, "bootstrap-test-secret");
        controller.Request.Headers["X-Platform-Admin-Bootstrap-Key"] =
            "bootstrap-test-secret";

        var registration = await controller.Register(
            new PlatformAdminBootstrapRequestDto
            {
                Name = "First Admin",
                Email = "first.admin@example.com",
                Password = "Bootstrap password"
            },
            CancellationToken.None);

        var tokenResponse = Assert.IsType<AuthTokenResponse>(
            Assert.IsType<OkObjectResult>(registration.Result).Value);
        var user = await context.Users
            .IgnoreQueryFilters()
            .SingleAsync();
        Assert.Equal("First Admin", user.Name);
        Assert.Equal("first.admin@example.com", user.Email);
        Assert.Equal(GlobalUserRole.PlatformAdmin, user.Role);
        Assert.True(user.IsActive);
        Assert.Null(user.StoreId);
        Assert.StartsWith("$2", user.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("Bootstrap password", user.PasswordHash));
        Assert.Empty(await context.StoreMemberships.ToListAsync());
        Assert.NotEmpty(tokenResponse.AccessToken);

        var login = await controller.Login(
            new LoginRequestDto
            {
                Email = "first.admin@example.com",
                Password = "Bootstrap password"
            },
            CancellationToken.None);

        var loginResponse = Assert.IsType<AuthTokenResponse>(
            Assert.IsType<OkObjectResult>(login.Result).Value);
        Assert.Equal(tokenResponse.UserId, loginResponse.UserId);
        Assert.Contains(
            new JwtSecurityTokenHandler().ReadJwtToken(loginResponse.AccessToken).Claims,
            claim => claim.Type == ClaimTypes.Role &&
                     claim.Value == GlobalUserRole.PlatformAdmin);
    }

    [Fact]
    public async Task BootstrapFailsClosedWhenConfiguredSecretIsMissing()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var controller = CreateController(context, bootstrapSecret: null);
        controller.Request.Headers["X-Platform-Admin-Bootstrap-Key"] =
            "bootstrap-test-secret";

        var result = await controller.Register(
            CreateBootstrapRequest(),
            CancellationToken.None);

        AssertBootstrapUnauthorized(result.Result);
        Assert.Empty(await context.Users.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task BootstrapRejectsMissingOrIncorrectHeaderSecret()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var controller = CreateController(context, "bootstrap-test-secret");

        var missingHeader = await controller.Register(
            CreateBootstrapRequest(),
            CancellationToken.None);
        AssertBootstrapUnauthorized(missingHeader.Result);

        controller.Request.Headers["X-Platform-Admin-Bootstrap-Key"] = "wrong-secret";
        var wrongHeader = await controller.Register(
            CreateBootstrapRequest(),
            CancellationToken.None);
        AssertBootstrapUnauthorized(wrongHeader.Result);
        Assert.Empty(await context.Users.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task BootstrapDeniesEveryAttemptAfterAnAdminExists()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var controller = CreateController(context, "bootstrap-test-secret");
        controller.Request.Headers["X-Platform-Admin-Bootstrap-Key"] =
            "bootstrap-test-secret";

        var first = await controller.Register(
            CreateBootstrapRequest(),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(first.Result);

        var repeated = await controller.Register(
            new PlatformAdminBootstrapRequestDto
            {
                Name = "Second Admin",
                Email = "second.admin@example.com",
                Password = "Another password"
            },
            CancellationToken.None);

        var conflict = Assert.IsType<ConflictObjectResult>(repeated.Result);
        Assert.Equal(StatusCodes.Status409Conflict, conflict.StatusCode);
        Assert.Equal(
            "Platform admin bootstrap registration is unavailable.",
            conflict.Value!.GetType().GetProperty("message")!.GetValue(conflict.Value));
        Assert.Single(await context.Users.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task BootstrapIsDeniedWhenOnlyAnInactivePlatformAdminExists()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        await CreateUserAsync(
            context,
            "inactive-platform@example.com",
            "Admin password",
            GlobalUserRole.PlatformAdmin,
            isActive: false);
        var controller = CreateController(context, "bootstrap-test-secret");
        controller.Request.Headers["X-Platform-Admin-Bootstrap-Key"] =
            "bootstrap-test-secret";

        var result = await controller.Register(
            new PlatformAdminBootstrapRequestDto
            {
                Name = "Second Admin",
                Email = "second.admin@example.com",
                Password = "Another password"
            },
            CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result.Result);
        Assert.Single(await context.Users.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task BootstrapRejectsPasswordOver72Utf8Bytes()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var controller = CreateController(context, "bootstrap-test-secret");
        controller.Request.Headers["X-Platform-Admin-Bootstrap-Key"] =
            "bootstrap-test-secret";

        var result = await controller.Register(
            new PlatformAdminBootstrapRequestDto
            {
                Name = "First Admin",
                Email = "first.admin@example.com",
                Password = new string('é', 37)
            },
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Empty(await context.Users.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task LoginReturnsTokenWithPlatformAdminRoleForActiveAdmin()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var admin = await CreateUserAsync(
            context,
            "platform@example.com",
            "Admin password",
            GlobalUserRole.PlatformAdmin);

        var result = await CreateController(context).Login(
            new LoginRequestDto
            {
                Email = admin.Email,
                Password = "Admin password"
            },
            CancellationToken.None);

        var response = Assert.IsType<AuthTokenResponse>(
            Assert.IsType<OkObjectResult>(result.Result).Value);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);
        Assert.Contains(
            token.Claims,
            claim => claim.Type == ClaimTypes.Role &&
                     claim.Value == GlobalUserRole.PlatformAdmin);
    }

    [Fact]
    public async Task LoginAcceptsLegacyFixedTimeComparedAdminPassword()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var admin = await CreateUserAsync(
            context,
            "legacy-platform@example.com",
            "Legacy password",
            GlobalUserRole.PlatformAdmin,
            useLegacyPassword: true);

        var result = await CreateController(context).Login(
            new LoginRequestDto
            {
                Email = admin.Email,
                Password = "Legacy password"
            },
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.StartsWith("$2", admin.PasswordHash);
    }

    [Fact]
    public async Task LoginDeniesRegularUserWithGenericUnauthorizedResponse()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var user = await CreateUserAsync(
            context,
            "user@example.com",
            "Regular password",
            "User");

        var result = await CreateController(context).Login(
            new LoginRequestDto
            {
                Email = user.Email,
                Password = "Regular password"
            },
            CancellationToken.None);

        AssertGenericUnauthorized(result.Result);
    }

    [Fact]
    public async Task LoginDeniesInactiveAdminWithGenericUnauthorizedResponse()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var admin = await CreateUserAsync(
            context,
            "inactive-platform@example.com",
            "Admin password",
            GlobalUserRole.PlatformAdmin,
            isActive: false);

        var result = await CreateController(context).Login(
            new LoginRequestDto
            {
                Email = admin.Email,
                Password = "Admin password"
            },
            CancellationToken.None);

        AssertGenericUnauthorized(result.Result);
    }

    [Fact]
    public async Task LoginDeniesInvalidCredentialsWithGenericUnauthorizedResponse()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        await CreateUserAsync(
            context,
            "platform@example.com",
            "Admin password",
            GlobalUserRole.PlatformAdmin);

        var result = await CreateController(context).Login(
            new LoginRequestDto
            {
                Email = "platform@example.com",
                Password = "Incorrect password"
            },
            CancellationToken.None);

        AssertGenericUnauthorized(result.Result);
    }

    [Fact]
    public async Task LoginRejectsPasswordOver72Utf8BytesLikeRegularLogin()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        var admin = await CreateUserAsync(
            context,
            "platform@example.com",
            "Admin password",
            GlobalUserRole.PlatformAdmin);

        var result = await CreateController(context).Login(
            new LoginRequestDto
            {
                Email = admin.Email,
                Password = new string('x', 73)
            },
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
        Assert.Equal(
            "Password must not exceed 72 UTF-8 bytes.",
            badRequest.Value!.GetType().GetProperty("message")!.GetValue(badRequest.Value));
    }

    private static void AssertGenericUnauthorized(IActionResult? result)
    {
        var unauthorized = Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthorized.StatusCode);
        Assert.Equal(
            "Invalid email or password.",
            unauthorized.Value!.GetType().GetProperty("message")!.GetValue(unauthorized.Value));
    }

    private static async Task<SqliteConnection> CreateConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static AppDbContext CreateContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        return new AppDbContext(options, new StoreContext());
    }

    private static async Task<User> CreateUserAsync(
        AppDbContext context,
        string email,
        string password,
        string role,
        bool isActive = true,
        bool useLegacyPassword = false)
    {
        var passwordHash = useLegacyPassword
            ? string.Empty
            : BCrypt.Net.BCrypt.HashPassword(password);
        var user = new User
        {
            Name = "Test User",
            Email = email,
            PasswordHash = passwordHash,
            Password = useLegacyPassword ? password : passwordHash,
            Role = role,
            IsActive = isActive
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static SuperAdminAuthController CreateController(
        AppDbContext context,
        string? bootstrapSecret = "bootstrap-test-secret")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-signing-key-with-at-least-32-bytes",
                ["Jwt:Issuer"] = "ShopAPI.Tests",
                ["Jwt:Audience"] = "ShopAPI.Tests",
                ["PlatformAdmin:BootstrapKey"] = bootstrapSecret
            })
            .Build();
        var controller = new SuperAdminAuthController(
            context,
            new AuthTokenService(context, configuration),
            configuration);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return controller;
    }

    private static PlatformAdminBootstrapRequestDto CreateBootstrapRequest() =>
        new()
        {
            Name = "First Admin",
            Email = "first.admin@example.com",
            Password = "Bootstrap password"
        };

    private static void AssertBootstrapUnauthorized(IActionResult? result)
    {
        var unauthorized = Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthorized.StatusCode);
        Assert.Equal(
            "Platform admin bootstrap registration is unavailable.",
            unauthorized.Value!.GetType().GetProperty("message")!
                .GetValue(unauthorized.Value));
    }
}

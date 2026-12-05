using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ShopAPI.Controllers;
using ShopAPI.Data;
using ShopAPI.Middleware;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class StoreAccessAndProfileTests
{
    [Fact]
    public async Task StoreScopedEndpointRequiresHeaderAndRejectsOtherShops()
    {
        await using var connection = await CreateConnectionAsync();
        var (managerId, customerId) = await SeedUsersAndStoresAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var unauthenticated = await client.GetAsync("/api/test/shop-admin");
        Assert.Equal(StatusCodes.Status401Unauthorized, (int)unauthenticated.StatusCode);

        using var missingHeader = await SendAsync(
            client,
            "/api/test/shop-admin",
            managerId);
        Assert.Equal(StatusCodes.Status400BadRequest, (int)missingHeader.StatusCode);

        using var inaccessibleShop = await SendAsync(
            client,
            "/api/test/shop-admin",
            managerId,
            storeId: 2);
        Assert.Equal(StatusCodes.Status403Forbidden, (int)inaccessibleShop.StatusCode);

        using var forbiddenAdminOperation = await SendAsync(
            client,
            "/api/test/shop-admin",
            customerId,
            storeId: 1);
        Assert.Equal(StatusCodes.Status403Forbidden, (int)forbiddenAdminOperation.StatusCode);

        using var authorized = await SendAsync(
            client,
            "/api/test/shop-context",
            managerId,
            storeId: 1);
        Assert.Equal(StatusCodes.Status200OK, (int)authorized.StatusCode);
        using var json = await JsonDocument.ParseAsync(
            await authorized.Content.ReadAsStreamAsync());
        Assert.Equal(1, json.RootElement.GetProperty("storeId").GetInt32());
    }

    [Fact]
    public async Task SetupApprovalDoesNotRequireStoreHeaderForAuthenticatedRequest()
    {
        await using var connection = await CreateConnectionAsync();
        var (managerId, _) = await SeedUsersAndStoresAsync(connection);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AppDbContext(options);
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("UserId", managerId.ToString())],
                authenticationType: "Test"))
        };
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.Path = "/api/stores/1/setup-approve";
        var nextWasCalled = false;
        var middleware = new StoreAccessMiddleware(
            _ =>
            {
                nextWasCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<StoreAccessMiddleware>.Instance);

        await middleware.InvokeAsync(httpContext, db, new StoreContext());

        Assert.True(nextWasCalled);
        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
    }

    [Fact]
    public async Task GlobalProfileWorksWithoutStoreHeaderAndValidatesBeforeReturningSuccess()
    {
        await using var connection = await CreateConnectionAsync();
        var (userId, _) = await SeedUsersAndStoresAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var getRequest = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/customers/me/profile");
        AddUserHeader(getRequest, userId);
        Assert.Null(getRequest.Content);
        using var getResponse = await client.SendAsync(getRequest);
        Assert.Equal(StatusCodes.Status200OK, (int)getResponse.StatusCode);

        using var missingProfile = await SendAsync(
            client,
            "/api/customers/me/profile",
            userId: 999);
        Assert.Equal(StatusCodes.Status404NotFound, (int)missingProfile.StatusCode);

        using var invalidPut = await SendProfileUpdateAsync(
            client,
            userId,
            """{"name":"","email":"not-an-email","phoneNumber":"abc"}""");
        Assert.Equal(StatusCodes.Status400BadRequest, (int)invalidPut.StatusCode);

        using var validPut = await SendProfileUpdateAsync(
            client,
            userId,
            """{"name":"Updated Name","email":"updated@example.com","phoneNumber":"9876543210"}""");
        Assert.Equal(StatusCodes.Status200OK, (int)validPut.StatusCode);
        using var profile = await JsonDocument.ParseAsync(
            await validPut.Content.ReadAsStreamAsync());
        Assert.Equal(userId, profile.RootElement.GetProperty("id").GetInt32());
        Assert.Equal("Updated Name", profile.RootElement.GetProperty("name").GetString());
        Assert.Equal("updated@example.com", profile.RootElement.GetProperty("email").GetString());
        Assert.Equal("9876543210", profile.RootElement.GetProperty("phoneNumber").GetString());

        using var duplicateEmail = await SendProfileUpdateAsync(
            client,
            userId,
            """{"name":"Updated Name","email":"other@example.com","phoneNumber":"9876543210"}""");
        Assert.Equal(StatusCodes.Status409Conflict, (int)duplicateEmail.StatusCode);
    }

    private static async Task<WebApplication> CreateAppAsync(SqliteConnection connection)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(CustomersController).Assembly);
        builder.Services.AddScoped<StoreContext>();
        builder.Services.AddScoped<NotificationEventService>();
        builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        builder.Services
            .AddAuthentication("StoreScopeTest")
            .AddScheme<AuthenticationSchemeOptions, StoreScopeTestAuthHandler>(
                "StoreScopeTest",
                _ => { });
        builder.Services.AddAuthorization();

        var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseMiddleware<StoreAccessMiddleware>();
        app.UseAuthorization();
        app.MapControllers();
        app.MapGet(
                "/api/test/shop-admin",
                () => Results.Ok())
            .RequireAuthorization(policy => policy.RequireRole("Admin"));
        app.MapGet(
                "/api/test/shop-context",
                (StoreContext storeContext) => Results.Ok(new { storeId = storeContext.StoreId }))
            .RequireAuthorization();
        await app.StartAsync();
        return app;
    }

    private static async Task<(int ManagerId, int CustomerId)> SeedUsersAndStoresAsync(
        SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AppDbContext(options, new StoreContext());
        await db.Database.EnsureCreatedAsync();

        db.Stores.AddRange(
            new Store
            {
                Id = 1,
                Name = "First Shop",
                Code = "first",
                StoreName = "First Shop",
                StoreCode = "FIRST",
                Status = StoreStatus.Approved
            },
            new Store
            {
                Id = 2,
                Name = "Second Shop",
                Code = "second",
                StoreName = "Second Shop",
                StoreCode = "SECOND",
                Status = StoreStatus.Approved
            });
        await db.SaveChangesAsync();

        var manager = CreateUser("manager@example.com", storeId: 1);
        var customer = CreateUser("customer@example.com", storeId: 1);
        var duplicateEmailUser = CreateUser("other@example.com", storeId: null);
        db.Users.AddRange(manager, customer, duplicateEmailUser);
        await db.SaveChangesAsync();

        db.StoreMemberships.AddRange(
            new StoreMembership
            {
                UserId = manager.Id,
                StoreId = 1,
                Role = StoreRole.Admin,
                Status = MembershipStatus.Active
            },
            new StoreMembership
            {
                UserId = customer.Id,
                StoreId = 1,
                Role = StoreRole.Customer,
                Status = MembershipStatus.Active
            });
        await db.SaveChangesAsync();
        return (manager.Id, customer.Id);
    }

    private static User CreateUser(string email, int? storeId)
    {
        return new User
        {
            Name = "Profile User",
            Email = email,
            PasswordHash = "test-hash",
            Password = "test-hash",
            PhoneNumber = "1234567890",
            Mobile = "1234567890",
            Role = "User",
            StoreId = storeId,
            IsActive = true
        };
    }

    private static async Task<SqliteConnection> CreateConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string path,
        int userId,
        int? storeId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        AddUserHeader(request, userId);
        if (storeId is int selectedStoreId)
        {
            request.Headers.Add("X-Store-Id", selectedStoreId.ToString());
        }

        return client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> SendProfileUpdateAsync(
        HttpClient client,
        int userId,
        string json)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Put,
            "/api/customers/me/profile")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        AddUserHeader(request, userId);
        return client.SendAsync(request);
    }

    private static void AddUserHeader(HttpRequestMessage request, int userId)
    {
        request.Headers.Add("X-Test-User-Id", userId.ToString());
    }

    private sealed class StoreScopeTestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public StoreScopeTestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!int.TryParse(Request.Headers["X-Test-User-Id"], out var userId))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
            [
                new Claim("UserId", userId.ToString()),
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, "User")
            ], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}

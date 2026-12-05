using System.Security.Claims;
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
using Microsoft.Extensions.Options;
using ShopAPI.Controllers;
using ShopAPI.Data;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class CustomerCreditIntegrationTests
{
    [Fact]
    public async Task CreditRouteRequiresAuthenticationAndAppearsInSwagger()
    {
        await using var connection = await CreateConnectionAsync();
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/api/customers/me/credit");
        Assert.Equal(StatusCodes.Status401Unauthorized, (int)response.StatusCode);

        using var swaggerResponse = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(StatusCodes.Status200OK, (int)swaggerResponse.StatusCode);
        using var swagger = await JsonDocument.ParseAsync(
            await swaggerResponse.Content.ReadAsStreamAsync());
        var operation = swagger.RootElement
            .GetProperty("paths")
            .GetProperty("/api/customers/me/credit")
            .GetProperty("get");
        Assert.Contains(
            operation.GetProperty("parameters").EnumerateArray(),
            parameter =>
                parameter.GetProperty("name").GetString() == "X-Store-Id" &&
                parameter.GetProperty("required").GetBoolean());

        var superAdminLoginOperation = swagger.RootElement
            .GetProperty("paths")
            .GetProperty("/api/super-admin/auth/login")
            .GetProperty("post");
        if (superAdminLoginOperation.TryGetProperty("parameters", out var loginParameters))
        {
            Assert.DoesNotContain(
                loginParameters.EnumerateArray(),
                parameter => parameter.GetProperty("name").GetString() == "X-Store-Id");
        }

        var superAdminRegisterOperation = swagger.RootElement
            .GetProperty("paths")
            .GetProperty("/api/super-admin/auth/register")
            .GetProperty("post");
        var registerParameters = superAdminRegisterOperation
            .GetProperty("parameters")
            .EnumerateArray()
            .ToArray();
        var bootstrapKey = Assert.Single(
            registerParameters,
            parameter =>
                parameter.GetProperty("name").GetString() ==
                "X-Platform-Admin-Bootstrap-Key");
        Assert.True(bootstrapKey.GetProperty("required").GetBoolean());
        Assert.DoesNotContain(
            registerParameters,
            parameter => parameter.GetProperty("name").GetString() == "X-Store-Id");

        var profileOperation = swagger.RootElement
            .GetProperty("paths")
            .GetProperty("/api/customers/me/profile")
            .GetProperty("get");
        if (profileOperation.TryGetProperty("parameters", out var profileParameters))
        {
            Assert.DoesNotContain(
                profileParameters.EnumerateArray(),
                parameter => parameter.GetProperty("name").GetString() == "X-Store-Id");
        }
    }

    [Fact]
    public async Task AuthenticatedCustomerGetsOwnStoreNameAndSavedSaleHistory()
    {
        await using var connection = await CreateConnectionAsync();
        var (customerId, _) = await SeedStoreAndCustomersAsync(connection, includeSale: true);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var response = await SendCreditRequestAsync(client, customerId, storeId: 1);
        Assert.Equal(StatusCodes.Status200OK, (int)response.StatusCode);

        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync());
        var credit = json.RootElement;
        Assert.Equal("Fresh Mart", credit.GetProperty("storeName").GetString());
        Assert.Equal(customerId, credit.GetProperty("customerId").GetInt32());
        Assert.Equal(500, credit.GetProperty("outstandingUdhari").GetDecimal());
        var sale = Assert.Single(credit.GetProperty("sales").EnumerateArray().ToArray());
        Assert.Equal("B-123", sale.GetProperty("billNo").GetString());
        Assert.Equal(1200, sale.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(700, sale.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(500, sale.GetProperty("udhariAmount").GetDecimal());
        Assert.Equal(500, sale.GetProperty("remainingAmount").GetDecimal());
        Assert.Equal(
            "2026-11-23T10:00:00+00:00",
            sale.GetProperty("createdAt").GetString());
    }

    [Fact]
    public async Task CustomerCannotReadCreditFromAnUnjoinedStore()
    {
        await using var connection = await CreateConnectionAsync();
        var (customerId, _) = await SeedStoreAndCustomersAsync(connection, includeSale: true);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var response = await SendCreditRequestAsync(client, customerId, storeId: 2);

        Assert.Equal(StatusCodes.Status403Forbidden, (int)response.StatusCode);
    }

    [Fact]
    public async Task CustomerWithoutCreditGetsEmptyHistoryAndZeroBalanceOverHttp()
    {
        await using var connection = await CreateConnectionAsync();
        var (_, noCreditCustomerId) =
            await SeedStoreAndCustomersAsync(connection, includeSale: false);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var response = await SendCreditRequestAsync(
            client,
            noCreditCustomerId,
            storeId: 1);

        Assert.Equal(StatusCodes.Status200OK, (int)response.StatusCode);
        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync());
        Assert.Equal(0, json.RootElement.GetProperty("outstandingUdhari").GetDecimal());
        Assert.Empty(json.RootElement.GetProperty("sales").EnumerateArray());
    }

    private static async Task<WebApplication> CreateAppAsync(SqliteConnection connection)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(CustomersController).Assembly);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
            options.OperationFilter<StoreIdHeaderOperationFilter>());
        builder.Services.AddScoped<StoreContext>();
        builder.Services.AddScoped<NotificationEventService>();
        builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        builder.Services
            .AddAuthentication("CreditTest")
            .AddScheme<AuthenticationSchemeOptions, CreditTestAuthHandler>(
                "CreditTest",
                _ => { });
        builder.Services.AddAuthorization();

        var app = builder.Build();
        app.UseSwagger();
        app.UseRouting();
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            if (context.User.Identity?.IsAuthenticated == true &&
                int.TryParse(context.Request.Headers["X-Store-Id"], out var storeId))
            {
                ((ClaimsIdentity)context.User.Identity).AddClaim(
                    new Claim("StoreId", storeId.ToString()));
                context.RequestServices.GetRequiredService<StoreContext>().StoreId = storeId;
            }

            await next();
        });
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static async Task<(int CustomerId, int NoCreditCustomerId)> SeedStoreAndCustomersAsync(
        SqliteConnection connection,
        bool includeSale)
    {
        var storeContext = new StoreContext { StoreId = 1 };
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AppDbContext(options, storeContext);
        await db.Database.EnsureCreatedAsync();

        db.Stores.AddRange(
            new Store
            {
                Id = 1,
                Name = "Store One",
                Code = "store-one",
                StoreName = "Fresh Mart",
                StoreCode = "FRESH-MART",
                Status = StoreStatus.Approved
            },
            new Store
            {
                Id = 2,
                Name = "Store Two",
                Code = "store-two",
                StoreName = "Other Shop",
                StoreCode = "OTHER-SHOP",
                Status = StoreStatus.Approved
            });

        var customer = CreateCustomer("credit@example.com", "9876543210");
        var noCreditCustomer = CreateCustomer("no-credit@example.com", "9876543211");
        db.Users.AddRange(customer, noCreditCustomer);
        await db.SaveChangesAsync();

        db.StoreMemberships.AddRange(
            new StoreMembership
            {
                UserId = customer.Id,
                StoreId = 1,
                Role = StoreRole.Customer,
                Status = MembershipStatus.Active
            },
            new StoreMembership
            {
                UserId = noCreditCustomer.Id,
                StoreId = 1,
                Role = StoreRole.Customer,
                Status = MembershipStatus.Active
            });

        if (includeSale)
        {
            db.Sales.Add(new Sale
            {
                StoreId = 1,
                BillNo = "B-123",
                CustomerId = customer.Id,
                CustomerName = customer.Name,
                CustomerPhone = customer.PhoneNumber,
                GrandTotal = 1200,
                PaidAmount = 700,
                RemainingAmount = 500,
                PaymentMode = "Cash",
                CreatedAt = new DateTime(2026, 11, 23, 10, 0, 0, DateTimeKind.Utc)
            });
        }

        await db.SaveChangesAsync();
        return (customer.Id, noCreditCustomer.Id);
    }

    private static User CreateCustomer(string email, string phoneNumber)
    {
        return new User
        {
            Name = "Credit Customer",
            Email = email,
            Password = "test-password-hash",
            PasswordHash = "test-password-hash",
            PhoneNumber = phoneNumber,
            Mobile = phoneNumber,
            Role = "User",
            IsActive = true
        };
    }

    private static async Task<SqliteConnection> CreateConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static Task<HttpResponseMessage> SendCreditRequestAsync(
        HttpClient client,
        int customerId,
        int storeId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/customers/me/credit");
        request.Headers.Add("X-Test-User-Id", customerId.ToString());
        request.Headers.Add("X-Store-Id", storeId.ToString());
        return client.SendAsync(request);
    }

    private sealed class CreditTestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public CreditTestAuthHandler(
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
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, "User")
            ], Scheme.Name);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}

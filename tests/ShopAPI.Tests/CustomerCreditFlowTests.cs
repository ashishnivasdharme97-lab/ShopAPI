using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Controllers;
using ShopAPI.Data;
using ShopAPI.DTOs;
using ShopAPI.DTOs.Sales;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class CustomerCreditFlowTests
{
    private static readonly JsonSerializerOptions WebJsonOptions =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task RegisteredSaleAppearsInSelectedStoreCreditAndRetryDoesNotDuplicate()
    {
        await using var connection = await CreateConnectionAsync();
        var storeContext = new StoreContext { StoreId = 1 };
        await using var db = CreateContext(connection, storeContext);
        await db.Database.EnsureCreatedAsync();
        var product = await CreateStoreAsync(db, 1);
        var customer = await CreateCustomerAsync(db, "customer@example.com", "9876543210");
        await AddCustomerMembershipAsync(db, customer.Id, 1);

        var saleController = CreateSalesController(db, storeContext, 900);
        var request = new CreateSaleDto
        {
            UserId = customer.Id,
            IdempotencyKey = "registered-sale-001",
            TotalAmount = 1200,
            PaidAmount = 700,
            UdhariAmount = 500,
            DueDate = new DateOnly(2026, 11, 30),
            PaymentMode = "Cash",
            Items =
            [
                new SaleItemDto
                {
                    ProductId = product.Id,
                    Rate = 120,
                    Quantity = 10,
                    Amount = 1200
                }
            ]
        };

        var created = Assert.IsType<OkObjectResult>(
            await saleController.CreateSale(request, CancellationToken.None));
        using var createdJson = JsonDocument.Parse(
            JsonSerializer.Serialize(created.Value, WebJsonOptions));
        Assert.False(createdJson.RootElement.GetProperty("smsProviderConfigured").GetBoolean());
        Assert.False(createdJson.RootElement.GetProperty("smsSent").GetBoolean());
        Assert.Equal("2026-11-30", createdJson.RootElement.GetProperty("dueDate").GetString());
        Assert.Equal(500, createdJson.RootElement.GetProperty("udhariAmount").GetDecimal());
        Assert.Equal(
            createdJson.RootElement.GetProperty("createdAt").GetDateTime(),
            createdJson.RootElement.GetProperty("createdAtUtc").GetDateTime());

        var savedSale = await db.Sales.SingleAsync();
        Assert.Equal(1, savedSale.StoreId);
        Assert.Equal(customer.Id, savedSale.CustomerId);
        Assert.Equal(500, savedSale.RemainingAmount);
        Assert.Equal(new DateOnly(2026, 11, 30), savedSale.DueDate);
        Assert.Equal(1, await db.SaleItems.CountAsync());

        var replay = Assert.IsType<OkObjectResult>(
            await saleController.CreateSale(request, CancellationToken.None));
        using var replayJson = JsonDocument.Parse(
            JsonSerializer.Serialize(replay.Value, WebJsonOptions));
        Assert.Equal(
            createdJson.RootElement.GetProperty("saleId").GetInt32(),
            replayJson.RootElement.GetProperty("saleId").GetInt32());
        Assert.Equal(1, await db.Sales.CountAsync());
        Assert.Equal(1, await db.SaleItems.CountAsync());
        Assert.Equal(10, (await db.Products.SingleAsync()).Quantity);

        var creditResult = await CreateCustomersController(
                db,
                storeContext,
                customer.Id)
            .GetMyCredit(CancellationToken.None);
        var credit = Assert.IsType<OkObjectResult>(creditResult);
        using var creditJson = JsonDocument.Parse(
            JsonSerializer.Serialize(credit.Value, WebJsonOptions));
        var creditBody = creditJson.RootElement;
        Assert.Equal(customer.Id, creditBody.GetProperty("customerId").GetInt32());
        Assert.Equal("Customer", creditBody.GetProperty("customerName").GetString());
        Assert.Equal("Store 1", creditBody.GetProperty("storeName").GetString());
        Assert.Equal("9876543210", creditBody.GetProperty("phoneNumber").GetString());
        Assert.True(creditBody.GetProperty("isRegistered").GetBoolean());
        Assert.Equal(500, creditBody.GetProperty("outstandingUdhari").GetDecimal());
        var saleHistory = Assert.Single(creditBody.GetProperty("sales").EnumerateArray().ToArray());
        Assert.Equal(savedSale.BillNo, saleHistory.GetProperty("billNo").GetString());
        Assert.Equal(1200, saleHistory.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(700, saleHistory.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(500, saleHistory.GetProperty("udhariAmount").GetDecimal());
        Assert.Equal("2026-11-30", saleHistory.GetProperty("dueDate").GetString());
    }

    [Fact]
    public async Task CustomerCannotReadCreditOrCreateSaleForAnotherStore()
    {
        await using var connection = await CreateConnectionAsync();
        var storeContext = new StoreContext { StoreId = 2 };
        await using var db = CreateContext(connection, storeContext);
        await db.Database.EnsureCreatedAsync();
        await CreateStoreEntityAsync(db, 1);
        await CreateStoreEntityAsync(db, 2);
        var customer = await CreateCustomerAsync(db, "multishop@example.com", "9876543210");
        await AddCustomerMembershipAsync(db, customer.Id, 1);

        var saleResult = await CreateSalesController(db, storeContext, 900)
            .CreateSale(
                new CreateSaleDto
                {
                    UserId = customer.Id,
                    TotalAmount = 10,
                    PaidAmount = 10,
                    PaymentMode = "Cash",
                    Items =
                    [
                        new SaleItemDto
                        {
                            ProductId = 1,
                            Rate = 10,
                            Quantity = 1,
                            Amount = 10
                        }
                    ]
                },
                CancellationToken.None);

        var saleProblem = Assert.IsType<ProblemDetails>(
            Assert.IsType<ObjectResult>(saleResult).Value);
        Assert.Equal("customer_not_found", saleProblem.Extensions["code"]);
        Assert.Empty(await db.Sales.ToListAsync());

        var creditResult = await CreateCustomersController(db, storeContext, customer.Id)
            .GetMyCredit(CancellationToken.None);
        Assert.IsType<ForbidResult>(creditResult);
    }

    [Fact]
    public async Task CustomerWithoutCreditGetsEmptyHistoryAndZeroBalance()
    {
        await using var connection = await CreateConnectionAsync();
        var storeContext = new StoreContext { StoreId = 1 };
        await using var db = CreateContext(connection, storeContext);
        await db.Database.EnsureCreatedAsync();
        await CreateStoreEntityAsync(db, 1);
        var customer = await CreateCustomerAsync(db, "no-credit@example.com", "9876543210");
        await AddCustomerMembershipAsync(db, customer.Id, 1);

        var result = Assert.IsType<OkObjectResult>(
            await CreateCustomersController(db, storeContext, customer.Id)
                .GetMyCredit(CancellationToken.None));

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result.Value, WebJsonOptions));
        Assert.Equal(0, json.RootElement.GetProperty("outstandingUdhari").GetDecimal());
        Assert.Empty(json.RootElement.GetProperty("sales").EnumerateArray());
    }

    [Fact]
    public async Task CustomerCannotSeeAnotherCustomersSalesInTheSameStore()
    {
        await using var connection = await CreateConnectionAsync();
        var storeContext = new StoreContext { StoreId = 1 };
        await using var db = CreateContext(connection, storeContext);
        await db.Database.EnsureCreatedAsync();
        var product = await CreateStoreAsync(db, 1);
        var authenticatedCustomer = await CreateCustomerAsync(
            db,
            "authenticated@example.com",
            "9876543210");
        var otherCustomer = await CreateCustomerAsync(
            db,
            "other-customer@example.com",
            "9876543211");
        await AddCustomerMembershipAsync(db, authenticatedCustomer.Id, 1);
        await AddCustomerMembershipAsync(db, otherCustomer.Id, 1);

        var sale = await CreateSalesController(db, storeContext, 900).CreateSale(
            SaleRequest(otherCustomer.Id, "other-customer-sale", product.Id, 100, 40, 60),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(sale);

        var result = Assert.IsType<OkObjectResult>(
            await CreateCustomersController(db, storeContext, authenticatedCustomer.Id)
                .GetMyCredit(CancellationToken.None));

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result.Value, WebJsonOptions));
        Assert.Equal(authenticatedCustomer.Id, json.RootElement.GetProperty("customerId").GetInt32());
        Assert.Equal(0, json.RootElement.GetProperty("outstandingUdhari").GetDecimal());
        Assert.Empty(json.RootElement.GetProperty("sales").EnumerateArray());
    }

    [Fact]
    public async Task SameCustomerHasIndependentCreditBalancesForEachShop()
    {
        await using var connection = await CreateConnectionAsync();
        var storeContext = new StoreContext { StoreId = 1 };
        await using var db = CreateContext(connection, storeContext);
        await db.Database.EnsureCreatedAsync();
        var firstStoreProduct = await CreateStoreAsync(db, 1);
        await CreateStoreEntityAsync(db, 2);
        var customer = await CreateCustomerAsync(db, "two-shops@example.com", "9876543210");
        await AddCustomerMembershipAsync(db, customer.Id, 1);
        await AddCustomerMembershipAsync(db, customer.Id, 2);

        storeContext.StoreId = 2;
        var secondStoreProduct = await CreateProductForCurrentStoreAsync(db);

        storeContext.StoreId = 1;
        var firstSale = await CreateSalesController(db, storeContext, 900).CreateSale(
            SaleRequest(customer.Id, "first-store-sale", firstStoreProduct.Id, 100, 40, 60),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(firstSale);

        storeContext.StoreId = 2;
        var secondSale = await CreateSalesController(db, storeContext, 901).CreateSale(
            SaleRequest(customer.Id, "second-store-sale", secondStoreProduct.Id, 200, 120, 80),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(secondSale);

        var secondStoreCredit = Assert.IsType<OkObjectResult>(
            await CreateCustomersController(db, storeContext, customer.Id)
                .GetMyCredit(CancellationToken.None));
        using var secondCreditJson = JsonDocument.Parse(
            JsonSerializer.Serialize(secondStoreCredit.Value, WebJsonOptions));
        Assert.Equal(80, secondCreditJson.RootElement.GetProperty("outstandingUdhari").GetDecimal());
        Assert.Single(secondCreditJson.RootElement.GetProperty("sales").EnumerateArray());

        storeContext.StoreId = 1;
        var firstStoreCredit = Assert.IsType<OkObjectResult>(
            await CreateCustomersController(db, storeContext, customer.Id)
                .GetMyCredit(CancellationToken.None));
        using var firstCreditJson = JsonDocument.Parse(
            JsonSerializer.Serialize(firstStoreCredit.Value, WebJsonOptions));
        Assert.Equal(60, firstCreditJson.RootElement.GetProperty("outstandingUdhari").GetDecimal());
        Assert.Single(firstCreditJson.RootElement.GetProperty("sales").EnumerateArray());
    }

    [Fact]
    public async Task GuestCreditCanBeLookedUpByStoreAndPhoneThenLinked()
    {
        await using var connection = await CreateConnectionAsync();
        var storeContext = new StoreContext { StoreId = 1 };
        await using var db = CreateContext(connection, storeContext);
        await db.Database.EnsureCreatedAsync();
        var product = await CreateStoreAsync(db, 1);
        var customer = await CreateCustomerAsync(db, "guest@example.com", "9876543210");
        await AddCustomerMembershipAsync(db, customer.Id, 1);

        var saleResult = await CreateSalesController(db, storeContext, 900)
            .CreateSale(
                new CreateSaleDto
                {
                    IdempotencyKey = "guest-sale-001",
                    UserId = null,
                    CustomerName = "Guest Customer",
                    CustomerPhone = "98765-43210",
                    TotalAmount = 800,
                    PaidAmount = 300,
                    UdhariAmount = 500,
                    DueDate = new DateOnly(2026, 12, 1),
                    PaymentMode = "Cash",
                    Items =
                    [
                        new SaleItemDto
                        {
                            ProductId = product.Id,
                            Rate = 80,
                            Quantity = 10,
                            Amount = 800
                        }
                    ]
                },
                CancellationToken.None);

        Assert.IsType<OkObjectResult>(saleResult);
        var customersController = CreateCustomersController(db, storeContext, 900);
        var guestResult = Assert.IsType<OkObjectResult>(
            await customersController.GetGuestCredit(
                "9876543210",
                CancellationToken.None));
        using var guestJson = JsonDocument.Parse(
            JsonSerializer.Serialize(guestResult.Value, WebJsonOptions));
        Assert.False(guestJson.RootElement.GetProperty("isRegistered").GetBoolean());
        Assert.Equal(500, guestJson.RootElement.GetProperty("outstandingUdhari").GetDecimal());
        Assert.Equal(
            500,
            guestJson.RootElement.GetProperty("sales")[0]
                .GetProperty("remainingAmount").GetDecimal());

        var unlinkedCustomerCredit = Assert.IsType<OkObjectResult>(
            await CreateCustomersController(db, storeContext, customer.Id)
                .GetMyCredit(CancellationToken.None));
        using var unlinkedCreditJson = JsonDocument.Parse(
            JsonSerializer.Serialize(unlinkedCustomerCredit.Value, WebJsonOptions));
        Assert.Equal(0, unlinkedCreditJson.RootElement.GetProperty("outstandingUdhari").GetDecimal());
        Assert.Empty(unlinkedCreditJson.RootElement.GetProperty("sales").EnumerateArray());

        var linkResult = await customersController.LinkGuestCreditToRegisteredUser(
            customer.Id,
            new LinkGuestCustomerRequest("9876543210"),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(linkResult);
        var linkedSale = await db.Sales.SingleAsync();
        Assert.Equal(customer.Id, linkedSale.CustomerId);

        var myCreditResult = Assert.IsType<OkObjectResult>(
            await CreateCustomersController(db, storeContext, customer.Id)
                .GetMyCredit(CancellationToken.None));
        using var myCreditJson = JsonDocument.Parse(
            JsonSerializer.Serialize(myCreditResult.Value, WebJsonOptions));
        Assert.True(myCreditJson.RootElement.GetProperty("isRegistered").GetBoolean());
        Assert.Equal(500, myCreditJson.RootElement.GetProperty("outstandingUdhari").GetDecimal());

        var noLongerGuest = await customersController.GetGuestCredit(
            "9876543210",
            CancellationToken.None);
        var notFoundProblem = Assert.IsType<ProblemDetails>(
            Assert.IsType<ObjectResult>(noLongerGuest).Value);
        Assert.Equal("guest_credit_not_found", notFoundProblem.Extensions["code"]);
    }

    private static async Task<SqliteConnection> CreateConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static AppDbContext CreateContext(
        SqliteConnection connection,
        StoreContext storeContext)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        return new AppDbContext(options, storeContext);
    }

    private static async Task<Product> CreateStoreAsync(AppDbContext db, int storeId)
    {
        await CreateStoreEntityAsync(db, storeId);

        return await CreateProductForCurrentStoreAsync(db);
    }

    private static async Task<Product> CreateProductForCurrentStoreAsync(AppDbContext db)
    {
        var category = new Category { CategoryName = "Grocery" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        var product = new Product
        {
            ProductName = "Rice",
            Description = "",
            Price = 120,
            Quantity = 20,
            ProductImage = "",
            CategoryId = category.Id
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product;
    }

    private static CreateSaleDto SaleRequest(
        int customerId,
        string idempotencyKey,
        int productId,
        decimal totalAmount,
        decimal paidAmount,
        decimal udhariAmount)
    {
        return new CreateSaleDto
        {
            UserId = customerId,
            IdempotencyKey = idempotencyKey,
            TotalAmount = totalAmount,
            PaidAmount = paidAmount,
            UdhariAmount = udhariAmount,
            PaymentMode = "Cash",
            Items =
            [
                new SaleItemDto
                {
                    ProductId = productId,
                    Rate = totalAmount,
                    Quantity = 1,
                    Amount = totalAmount
                }
            ]
        };
    }

    private static async Task CreateStoreEntityAsync(AppDbContext db, int storeId)
    {
        db.Stores.Add(new Store
        {
            Id = storeId,
            Name = $"Store {storeId}",
            Code = $"store-{storeId}",
            StoreName = $"Store {storeId}",
            StoreCode = $"STORE-{storeId}",
            Status = StoreStatus.Approved
        });
        await db.SaveChangesAsync();
    }

    private static async Task<User> CreateCustomerAsync(
        AppDbContext db,
        string email,
        string phoneNumber)
    {
        var customer = new User
        {
            Name = "Customer",
            Email = email,
            Password = "test-password-hash",
            PasswordHash = "test-password-hash",
            PhoneNumber = phoneNumber,
            Mobile = phoneNumber,
            Role = "User",
            IsActive = true
        };
        db.Users.Add(customer);
        await db.SaveChangesAsync();
        return customer;
    }

    private static async Task AddCustomerMembershipAsync(
        AppDbContext db,
        int customerId,
        int storeId)
    {
        db.StoreMemberships.Add(new StoreMembership
        {
            UserId = customerId,
            StoreId = storeId,
            Role = StoreRole.Customer,
            Status = MembershipStatus.Active
        });
        await db.SaveChangesAsync();
    }

    private static SalesController CreateSalesController(
        AppDbContext db,
        StoreContext storeContext,
        int authenticatedUserId)
    {
        var controller = new SalesController(
            db,
            new NotificationEventService(db, storeContext));
        SetPrincipal(controller, storeContext, authenticatedUserId);
        return controller;
    }

    private static CustomersController CreateCustomersController(
        AppDbContext db,
        StoreContext storeContext,
        int authenticatedUserId)
    {
        var controller = new CustomersController(
            db,
            new NotificationEventService(db, storeContext),
            storeContext);
        SetPrincipal(controller, storeContext, authenticatedUserId);
        return controller;
    }

    private static void SetPrincipal(
        ControllerBase controller,
        StoreContext storeContext,
        int authenticatedUserId)
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("UserId", authenticatedUserId.ToString()),
                    new Claim(ClaimTypes.NameIdentifier, authenticatedUserId.ToString()),
                    new Claim("StoreId", storeContext.StoreId!.Value.ToString())
                ], "test"))
            }
        };
    }
}

using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ShopAPI.Controllers;
using ShopAPI.Data;
using ShopAPI.Models;
using ShopAPI.DTOs.Sales;
using ShopAPI.Middleware;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class SalesNotFoundTests
{
    [Fact]
    public async Task SaleRejectsCustomerWithoutActiveMembershipInSelectedShop()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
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
                Name = "Selected Shop",
                Code = "selected",
                StoreName = "Selected Shop",
                StoreCode = "SELECTED",
                Status = StoreStatus.Approved
            },
            new Store
            {
                Id = 2,
                Name = "Other Shop",
                Code = "other",
                StoreName = "Other Shop",
                StoreCode = "OTHER",
                Status = StoreStatus.Approved
            });
        await db.SaveChangesAsync();

        var customer = new User
        {
            Name = "Other Shop Customer",
            Email = "other-shop-customer@example.com",
            Password = "test-hash",
            PasswordHash = "test-hash",
            Role = "User"
        };
        db.Users.Add(customer);
        await db.SaveChangesAsync();
        db.StoreMemberships.Add(new StoreMembership
        {
            UserId = customer.Id,
            StoreId = 2,
            Role = StoreRole.Customer,
            Status = MembershipStatus.Active
        });
        await db.SaveChangesAsync();

        var controller = new SalesController(
            db,
            new NotificationEventService(db, storeContext));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("StoreId", "1")
                ], "test"))
            }
        };

        var result = await controller.CreateSale(
            new CreateSaleDto
            {
                UserId = customer.Id,
                TotalAmount = 100,
                PaidAmount = 100,
                PaymentMode = "Cash",
                Items =
                [
                    new SaleItemDto
                    {
                        ProductId = 1,
                        Rate = 100,
                        Quantity = 1,
                        Amount = 100
                    }
                ]
            },
            CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(response.Value);
        Assert.Equal(StatusCodes.Status404NotFound, response.StatusCode);
        Assert.Equal("customer_not_found", problem.Extensions["code"]);
        Assert.Empty(await db.Sales.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task UnmappedApiRouteReturnsRoutingProblemDetails()
    {
        await using var responseBody = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/not-a-route";
        context.Response.Body = responseBody;
        var nextWasCalled = false;
        var middleware = new ApiRouteNotFoundMiddleware(
            _ =>
            {
                nextWasCalled = true;
                return Task.CompletedTask;
            },
            NullLogger<ApiRouteNotFoundMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.False(nextWasCalled);
        Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        responseBody.Position = 0;
        using var document = await JsonDocument.ParseAsync(responseBody);
        Assert.Equal(
            "route_not_found",
            document.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            "API route not found",
            document.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task MissingProductReturnsActionResourceProblemDetails()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var storeContext = new StoreContext { StoreId = 1 };
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AppDbContext(options, storeContext);
        await db.Database.EnsureCreatedAsync();

        var controller = new SalesController(
            db,
            new NotificationEventService(db, storeContext));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("StoreId", "1")
                ], "test"))
            }
        };

        var result = await controller.CreateSale(
            new CreateSaleDto
            {
                CustomerName = "Guest Customer",
                CustomerPhone = "9876543210",
                TotalAmount = 1200,
                PaidAmount = 700,
                UdhariAmount = 500,
                DueDate = new DateOnly(2026, 11, 30),
                PaymentMode = "Cash",
                Items =
                [
                    new SaleItemDto
                    {
                        ProductId = 7,
                        Rate = 120,
                        Quantity = 10,
                        Amount = 1200
                    }
                ]
            },
            CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result);
        var problem = Assert.IsType<ProblemDetails>(response.Value);
        Assert.Equal(StatusCodes.Status404NotFound, response.StatusCode);
        Assert.Contains("application/problem+json", response.ContentTypes);
        Assert.Equal("product_not_found", problem.Extensions["code"]);
        Assert.Equal("product", problem.Extensions["resource"]);
        Assert.Contains("Product(s) 7", problem.Detail);
    }

}

using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Controllers;
using ShopAPI.Data;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class DashboardTests
{
    [Fact]
    public async Task DashboardCountsOnlyCustomersBelongingToSelectedShop()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var storeContext = new StoreContext { StoreId = 1 };
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var context = new AppDbContext(options, storeContext);
        await context.Database.EnsureCreatedAsync();

        context.Stores.AddRange(
            new Store { Id = 1, Name = "Shop 1", Code = "shop-1", StoreName = "Shop 1", StoreCode = "SHOP-1", Status = StoreStatus.Approved },
            new Store { Id = 2, Name = "Shop 2", Code = "shop-2", StoreName = "Shop 2", StoreCode = "SHOP-2", Status = StoreStatus.Approved });
        context.Users.AddRange(
            new User { Id = 1, Name = "Customer 1", Email = "customer1@example.com", Role = "User" },
            new User { Id = 2, Name = "Customer 2", Email = "customer2@example.com", Role = "User" });
        context.StoreMemberships.AddRange(
            new StoreMembership
            {
                UserId = 1,
                StoreId = 1,
                Role = StoreRole.Customer,
                Status = MembershipStatus.Active
            },
            new StoreMembership
            {
                UserId = 2,
                StoreId = 2,
                Role = StoreRole.Customer,
                Status = MembershipStatus.Active
            });
        await context.SaveChangesAsync();

        var controller = new SalesController(
            context,
            new NotificationEventService(context, storeContext));

        var response = Assert.IsType<OkObjectResult>(controller.Dashboard());
        var totalUsers = response.Value!.GetType().GetProperty("totalUsers")!;

        Assert.Equal(1, totalUsers.GetValue(response.Value));
    }
}

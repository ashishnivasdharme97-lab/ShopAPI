using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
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
using System.Text.Json;

namespace ShopAPI.Tests;

public sealed class StoreMembershipRoleTests
{
    [Fact]
    public async Task OwnerRegistrationIsIdempotentAndLoginAndMyShopsReturnShopOwner()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var owner = await CreateUserAsync(
            context,
            "owner@example.com",
            "Owner password");
        var request = new RegisterStoreRequest(
            "Ignored request name",
            "different@example.com",
            "9876543210",
            "not-used-for-authenticated-registration",
            "Owner Shop",
            "Owner address",
            "9876543210",
            "owner-registration-001");
        var storesController = CreateStoresController(context, owner.Id);

        Assert.IsType<OkObjectResult>(
            await storesController.Register(request, CancellationToken.None));

        var store = await context.Stores.SingleAsync();
        var membership = await context.StoreMemberships
            .IgnoreQueryFilters()
            .SingleAsync();
        Assert.Equal(owner.Id, store.OwnerUserId);
        Assert.Equal(StoreRole.ShopOwner, membership.Role);
        Assert.Equal(StoreStatus.Approved, store.Status);
        Assert.Equal(MembershipStatus.Active, membership.Status);

        Assert.IsType<OkObjectResult>(
            await storesController.Register(request, CancellationToken.None));
        Assert.Equal(1, await context.Stores.CountAsync());
        Assert.Equal(1, await context.StoreMemberships.CountAsync());

        membership.Role = StoreRole.Customer;
        await context.SaveChangesAsync();

        var login = await CreateAuthController(context).Login(
            new LoginRequestDto
            {
                Email = owner.Email,
                Password = "Owner password"
            },
            CancellationToken.None);
        var loginResponse = Assert.IsType<AuthTokenResponse>(
            Assert.IsType<OkObjectResult>(login.Result).Value);

        Assert.Equal(StoreRole.ShopOwner, Assert.Single(loginResponse.Shops!).Role);
        Assert.Equal(StoreRole.ShopOwner, membership.Role);

        var myShops = await storesController.MyShops(CancellationToken.None);
        var myShop = Assert.Single(
            Assert.IsAssignableFrom<IEnumerable<AccessibleShopDto>>(
                Assert.IsType<OkObjectResult>(myShops).Value));
        Assert.Equal(StoreRole.ShopOwner, myShop.Role);
    }

    [Fact]
    public async Task LoginAddsPlatformAdminClaimOnlyForProvisionedPlatformAdmin()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var admin = await CreateUserAsync(context, "platform@example.com", "Admin password");
        admin.Role = GlobalUserRole.PlatformAdmin;
        await context.SaveChangesAsync();

        var login = await CreateAuthController(context).Login(
            new LoginRequestDto
            {
                Email = admin.Email,
                Password = "Admin password"
            },
            CancellationToken.None);
        var response = Assert.IsType<AuthTokenResponse>(
            Assert.IsType<OkObjectResult>(login.Result).Value);
        var token = new JwtSecurityTokenHandler().ReadJwtToken(response.AccessToken);

        Assert.Contains(
            token.Claims,
            claim => claim.Type == ClaimTypes.Role &&
                     claim.Value == GlobalUserRole.PlatformAdmin);
    }

    [Fact]
    public async Task PlatformAdminShopApprovalActivatesOwnerAndCreatesAuditEntry()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var (owner, store) = await RegisterShopAsync(
            context,
            "owner@example.com",
            "Owner password",
            "Pending Shop");
        store.Status = StoreStatus.Pending;
        var membership = await context.StoreMemberships.IgnoreQueryFilters()
            .SingleAsync(item => item.StoreId == store.Id && item.UserId == owner.Id);
        membership.Status = MembershipStatus.Pending;
        await context.SaveChangesAsync();

        var controller = new SuperAdminController(context);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, "999"),
                    new Claim(ClaimTypes.Role, GlobalUserRole.PlatformAdmin)
                ], "Bearer"))
            }
        };

        var result = await controller.ApproveShop(store.Id, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(StoreStatus.Approved, store.Status);
        Assert.Equal(MembershipStatus.Active, membership.Status);
        var audit = await context.AdminAuditLogs
            .SingleAsync(item => item.Action == "shop.approved");
        Assert.Equal(999, audit.ActorUserId);
        Assert.Equal("shop.approved", audit.Action);
        Assert.Equal(store.Id, audit.TargetId);
    }

    [Fact]
    public async Task SuperAdminListEndpointsReturnPagedSafeDtos()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();
        Assert.Contains(
            "20261205073810_AddAdminAuditLogs",
            context.Database.GetMigrations());

        var (_, store) = await RegisterShopAsync(
            context,
            "owner@example.com",
            "Owner password",
            "Approved Shop");
        await CreateUserAsync(context, "customer@example.com", "Customer password");
        var controller = CreateSuperAdminController(context, actorId: 99);

        var shopsResult = await controller.GetShops(
            1, 10, "approved", StoreStatus.Approved, CancellationToken.None);
        var shops = Assert.IsType<SuperAdminPagedResponse<SuperAdminShopDto>>(
            Assert.IsType<OkObjectResult>(shopsResult.Result).Value);
        Assert.Equal(1, shops.TotalCount);
        Assert.Equal(store.Id, Assert.Single(shops.Items).Id);

        var customersResult = await controller.GetCustomers(
            1, 10, "customer", "active", CancellationToken.None);
        var customers = Assert.IsType<SuperAdminPagedResponse<SuperAdminCustomerDto>>(
            Assert.IsType<OkObjectResult>(customersResult.Result).Value);
        Assert.Equal("customer@example.com", Assert.Single(customers.Items).Email);

        var auditResult = await controller.GetAuditLogs(
            1, 10, null, null, null, null, null, null, CancellationToken.None);
        var audit = Assert.IsType<SuperAdminPagedResponse<SuperAdminAuditLogDto>>(
            Assert.IsType<OkObjectResult>(auditResult.Result).Value);
        Assert.Contains(audit.Items, entry => entry.Action == "shop.auto_approved");
    }

    [Fact]
    public async Task SuperAdminActionsValidateReasonsAndRejectInvalidTransitions()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var (_, store) = await RegisterShopAsync(
            context,
            "owner@example.com",
            "Owner password",
            "Review Shop");
        store.Status = StoreStatus.Pending;
        var customer = await CreateUserAsync(
            context,
            "customer@example.com",
            "Customer password");
        var controller = CreateSuperAdminController(context, actorId: 99);

        var emptyReason = await controller.RejectShop(
            store.Id,
            new SuperAdminReasonRequest { Reason = "   " },
            CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(emptyReason);

        var rejected = await controller.RejectShop(
            store.Id,
            new SuperAdminReasonRequest { Reason = "Incomplete application" },
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(rejected);
        Assert.Equal(StoreStatus.Rejected, store.Status);
        Assert.Equal(
            "Incomplete application",
            (await context.AdminAuditLogs.SingleAsync(
                item => item.Action == "shop.rejected")).Reason);
        Assert.IsType<ConflictObjectResult>(
            await controller.ApproveShop(store.Id, CancellationToken.None));

        Assert.IsType<BadRequestObjectResult>(
            (await controller.GetCustomers(
                1, 101, null, null, CancellationToken.None)).Result);
        Assert.IsType<BadRequestObjectResult>(
            await controller.SuspendCustomer(
                customer.Id,
                new SuperAdminReasonRequest { Reason = "" },
                CancellationToken.None));

        Assert.IsType<OkObjectResult>(
            await controller.SuspendCustomer(
                customer.Id,
                new SuperAdminReasonRequest { Reason = "Account review" },
                CancellationToken.None));
        Assert.False(customer.IsActive);
        Assert.Equal(
            "Account review",
            (await context.AdminAuditLogs.SingleAsync(
                item => item.Action == "customer.suspended")).Reason);
    }

    [Fact]
    public async Task AnotherUserRequestsApprovedShopAndReceivesCustomerRoleAfterApproval()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var (owner, store) = await RegisterShopAsync(
            context,
            "owner@example.com",
            "Owner password",
            "Owner Shop");
        store.Status = StoreStatus.Approved;
        var ownerMembership = await context.StoreMemberships
            .IgnoreQueryFilters()
            .SingleAsync(membership => membership.UserId == owner.Id);
        ownerMembership.Status = MembershipStatus.Active;
        await context.SaveChangesAsync();

        var customer = await CreateUserAsync(
            context,
            "customer@example.com",
            "Customer password");
        var joinResult = await CreateStoresController(context, customer.Id)
            .JoinRequest(store.Id, CancellationToken.None);
        var createdRequest = Assert.IsType<CreatedAtActionResult>(joinResult);
        Assert.Equal(StatusCodes.Status201Created, createdRequest.StatusCode);
        Assert.Equal(
            StatusCodes.Status409Conflict,
            Assert.IsType<ConflictObjectResult>(
                await CreateStoresController(context, customer.Id)
                    .JoinRequest(store.Id, CancellationToken.None))
                .StatusCode);
        Assert.Empty(await context.StoreMemberships
            .IgnoreQueryFilters()
            .Where(membership =>
                membership.UserId == customer.Id &&
                membership.StoreId == store.Id)
            .ToListAsync());
        var joinRequest = await context.StoreJoinRequests
            .IgnoreQueryFilters()
            .SingleAsync(request => request.UserId == customer.Id && request.StoreId == store.Id);
        Assert.Equal(JoinRequestStatus.Pending, joinRequest.Status);

        var approval = await CreateStoreMembershipsController(context, store.Id, StoreRole.ShopOwner)
            .Approve(joinRequest.Id, CancellationToken.None);
        Assert.IsType<OkObjectResult>(approval);

        var customerMembership = await context.StoreMemberships
            .IgnoreQueryFilters()
            .SingleAsync(membership => membership.UserId == customer.Id);
        Assert.Equal(StoreRole.Customer, customerMembership.Role);

        var login = await CreateAuthController(context).Login(
            new LoginRequestDto
            {
                Email = customer.Email,
                Password = "Customer password"
            },
            CancellationToken.None);
        var loginResponse = Assert.IsType<AuthTokenResponse>(
            Assert.IsType<OkObjectResult>(login.Result).Value);

        Assert.Equal(StoreRole.Customer, Assert.Single(loginResponse.Shops!).Role);
    }

    [Fact]
    public async Task UserWithMultipleShopsReceivesOwnerAndCustomerRolesPerShop()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var (owner, ownedShop) = await RegisterShopAsync(
            context,
            "owner@example.com",
            "Owner password",
            "Owned Shop");
        var (_, joinedShop) = await RegisterShopAsync(
            context,
            "other-owner@example.com",
            "Other owner password",
            "Other Shop");

        ownedShop.Status = StoreStatus.Approved;
        joinedShop.Status = StoreStatus.Approved;
        foreach (var membership in await context.StoreMemberships
                     .IgnoreQueryFilters()
                     .ToListAsync())
        {
            membership.Status = MembershipStatus.Active;
        }
        await context.SaveChangesAsync();

        var joinResult = await CreateStoresController(context, owner.Id)
            .JoinRequest(joinedShop.Id, CancellationToken.None);
        Assert.Equal(
            StatusCodes.Status201Created,
            Assert.IsType<CreatedAtActionResult>(joinResult).StatusCode);
        var request = await context.StoreJoinRequests
            .IgnoreQueryFilters()
            .SingleAsync(item => item.UserId == owner.Id && item.StoreId == joinedShop.Id);
        Assert.IsType<OkObjectResult>(
            await CreateStoreMembershipsController(context, joinedShop.Id, StoreRole.ShopOwner)
                .Approve(request.Id, CancellationToken.None));

        var login = await CreateAuthController(context).Login(
            new LoginRequestDto
            {
                Email = owner.Email,
                Password = "Owner password"
            },
            CancellationToken.None);
        var loginResponse = Assert.IsType<AuthTokenResponse>(
            Assert.IsType<OkObjectResult>(login.Result).Value);

        Assert.Equal(
            StoreRole.ShopOwner,
            loginResponse.Shops!.Single(shop => shop.StoreId == ownedShop.Id).Role);
        Assert.Equal(
            StoreRole.Customer,
            loginResponse.Shops!.Single(shop => shop.StoreId == joinedShop.Id).Role);
    }

    [Fact]
    public async Task OnlyShopManagerCanApproveAndApprovalAddsCustomerToMyShopsAndBilling()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var (owner, store) = await RegisterShopAsync(
            context,
            "owner@example.com",
            "Owner password",
            "Approved Shop");
        store.Status = StoreStatus.Approved;
        var ownerMembership = await context.StoreMemberships
            .IgnoreQueryFilters()
            .SingleAsync(item => item.UserId == owner.Id && item.StoreId == store.Id);
        ownerMembership.Status = MembershipStatus.Active;
        await context.SaveChangesAsync();

        var customer = await CreateUserAsync(context, "requested@example.com", "Customer password");
        var joinResult = await CreateStoresController(context, customer.Id)
            .JoinRequest(store.Id, CancellationToken.None);
        Assert.Equal(
            StatusCodes.Status201Created,
            Assert.IsType<CreatedAtActionResult>(joinResult).StatusCode);
        var request = await context.StoreJoinRequests
            .IgnoreQueryFilters()
            .SingleAsync(item => item.UserId == customer.Id && item.StoreId == store.Id);

        var forbiddenApproval = await CreateStoreMembershipsController(
                context,
                store.Id,
                StoreRole.Customer)
            .Approve(request.Id, CancellationToken.None);
        Assert.IsType<ForbidResult>(forbiddenApproval);
        Assert.Empty(await context.StoreMemberships
            .IgnoreQueryFilters()
            .Where(item => item.UserId == customer.Id && item.StoreId == store.Id)
            .ToListAsync());

        var approval = await CreateStoreMembershipsController(
                context,
                store.Id,
                StoreRole.ShopOwner)
            .Approve(request.Id, CancellationToken.None);
        Assert.IsType<OkObjectResult>(approval);

        var shops = await new AuthTokenService(
                context,
                CreateConfiguration())
            .GetAccessibleShopsAsync(customer.Id, CancellationToken.None);
        var approvedShop = Assert.Single(shops);
        Assert.Equal(store.Id, approvedShop.StoreId);
        Assert.Equal(MembershipStatus.Active, approvedShop.MembershipStatus);
        Assert.Equal(StoreStatus.Approved, approvedShop.StoreStatus);

        var myShops = Assert.IsAssignableFrom<IEnumerable<AccessibleShopDto>>(
            Assert.IsType<OkObjectResult>(
                await CreateStoresController(context, customer.Id)
                    .MyShops(CancellationToken.None))
                .Value);
        Assert.Contains(
            myShops,
            shop =>
                shop.StoreId == store.Id &&
                shop.MembershipStatus == MembershipStatus.Active &&
                shop.StoreStatus == StoreStatus.Approved);

        var customerController = CreateCustomersController(context, store.Id, owner.Id);
        var registeredUsers = Assert.IsAssignableFrom<IEnumerable<object>>(
            Assert.IsType<OkObjectResult>(
                await customerController.GetRegisteredUsers(CancellationToken.None))
                .Value);
        using var usersJson = JsonDocument.Parse(JsonSerializer.Serialize(registeredUsers));
        var billingCustomer = Assert.Single(usersJson.RootElement.EnumerateArray());
        Assert.Equal(customer.Id, billingCustomer.GetProperty("id").GetInt32());
        Assert.Equal(customer.Name, billingCustomer.GetProperty("name").GetString());
        Assert.Equal(customer.Email, billingCustomer.GetProperty("email").GetString());
        Assert.Equal(0, billingCustomer.GetProperty("outstandingUdhari").GetDecimal());
    }

    [Fact]
    public async Task MultiShopCustomerCreditAndOutstandingBalancesStayStoreScoped()
    {
        await using var connection = await CreateConnectionAsync();
        await using (var seedContext = CreateContext(connection))
        {
            await seedContext.Database.EnsureCreatedAsync();
            seedContext.Stores.AddRange(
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
            await seedContext.SaveChangesAsync();

            var customer = await CreateUserAsync(seedContext, "multi@example.com", "Customer password");
            seedContext.StoreMemberships.AddRange(
                new StoreMembership
                {
                    UserId = customer.Id,
                    StoreId = 1,
                    Role = StoreRole.Customer,
                    Status = MembershipStatus.Active
                },
                new StoreMembership
                {
                    UserId = customer.Id,
                    StoreId = 2,
                    Role = StoreRole.Customer,
                    Status = MembershipStatus.Active
                });
            seedContext.Sales.AddRange(
                CreateSale(1, customer.Id, "A-1", 1000, 800, 200),
                CreateSale(1, customer.Id, "A-2", 300, 250, 50),
                CreateSale(1, customer.Id, "A-3", 200, 200, 0),
                CreateSale(2, customer.Id, "B-1", 500, 100, 400));
            await seedContext.SaveChangesAsync();
        }

        await using var context = CreateContext(connection);
        var customerUser = await context.Users
            .IgnoreQueryFilters()
            .SingleAsync(user => user.Email == "multi@example.com");

        var firstShopCredit = await CreateCustomersController(
                context,
                storeId: 1,
                userId: customerUser.Id,
                role: StoreRole.Customer)
            .GetMyCredit(CancellationToken.None);
        var firstCredit = Assert.IsType<CustomerCreditResponseDto>(
            Assert.IsType<OkObjectResult>(firstShopCredit).Value);
        Assert.Equal(250, firstCredit.OutstandingUdhari);
        Assert.Equal(
            new[] { "A-1", "A-2", "A-3" },
            firstCredit.Sales.Select(sale => sale.BillNo).OrderBy(billNo => billNo));

        var secondShopCredit = await CreateCustomersController(
                context,
                storeId: 2,
                userId: customerUser.Id,
                role: StoreRole.Customer)
            .GetMyCredit(CancellationToken.None);
        var secondCredit = Assert.IsType<CustomerCreditResponseDto>(
            Assert.IsType<OkObjectResult>(secondShopCredit).Value);
        Assert.Equal(400, secondCredit.OutstandingUdhari);
        Assert.Equal(
            new[] { "B-1" },
            secondCredit.Sales.Select(sale => sale.BillNo).OrderBy(billNo => billNo));
    }

    [Fact]
    public async Task RejectingJoinRequestNeverCreatesActiveMembership()
    {
        await using var connection = await CreateConnectionAsync();
        await using var context = CreateContext(connection);
        await context.Database.EnsureCreatedAsync();

        var (owner, store) = await RegisterShopAsync(
            context,
            "owner@example.com",
            "Owner password",
            "Approved Shop");
        store.Status = StoreStatus.Approved;
        var ownerMembership = await context.StoreMemberships
            .IgnoreQueryFilters()
            .SingleAsync(item => item.UserId == owner.Id && item.StoreId == store.Id);
        ownerMembership.Status = MembershipStatus.Active;
        await context.SaveChangesAsync();

        var customer = await CreateUserAsync(
            context,
            "requested@example.com",
            "Customer password");
        Assert.IsType<CreatedAtActionResult>(
            await CreateStoresController(context, customer.Id)
                .JoinRequest(store.Id, CancellationToken.None));

        var joinRequest = await context.StoreJoinRequests
            .IgnoreQueryFilters()
            .SingleAsync(item =>
                item.UserId == customer.Id &&
                item.StoreId == store.Id);
        var rejection = await CreateStoreMembershipsController(
                context,
                store.Id,
                StoreRole.ShopOwner)
            .Reject(joinRequest.Id, CancellationToken.None);

        Assert.IsType<OkObjectResult>(rejection);
        Assert.Equal(JoinRequestStatus.Rejected, joinRequest.Status);
        Assert.Empty(await context.StoreMemberships
            .IgnoreQueryFilters()
            .Where(item =>
                item.UserId == customer.Id &&
                item.StoreId == store.Id)
            .ToListAsync());
        Assert.Equal(
            StatusCodes.Status409Conflict,
            Assert.IsType<ConflictObjectResult>(
                await CreateStoresController(context, customer.Id)
                    .JoinRequest(store.Id, CancellationToken.None))
                .StatusCode);
    }

    private static async Task<SqliteConnection> CreateConnectionAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static AppDbContext CreateContext(SqliteConnection connection)
    {
        return CreateContext(connection, new StoreContext());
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

    private static async Task<User> CreateUserAsync(
        AppDbContext context,
        string email,
        string password)
    {
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(password);
        var user = new User
        {
            Name = email.Split('@')[0],
            Email = email,
            PasswordHash = passwordHash,
            Password = passwordHash,
            Role = "User",
            IsActive = true
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static async Task<(User Owner, Store Store)> RegisterShopAsync(
        AppDbContext context,
        string email,
        string password,
        string shopName)
    {
        var controller = CreateStoresController(context);
        var request = new RegisterStoreRequest(
            email.Split('@')[0],
            email,
            "9876543210",
            password,
            shopName,
            "Shop address",
            "9876543210");

        Assert.IsType<OkObjectResult>(
            await controller.Register(request, CancellationToken.None));

        var owner = await context.Users
            .IgnoreQueryFilters()
            .SingleAsync(user => user.Email == email);
        var store = await context.Stores
            .SingleAsync(store => store.OwnerUserId == owner.Id);
        return (owner, store);
    }

    private static StoresController CreateStoresController(
        AppDbContext context,
        int? authenticatedUserId = null)
    {
        var configuration = CreateConfiguration();
        var authTokenService = new AuthTokenService(context, configuration);
        var notificationEvents = new NotificationEventService(context, new StoreContext());
        var controller = new StoresController(
            context,
            configuration,
            authTokenService,
            notificationEvents);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = CreatePrincipal(authenticatedUserId)
            }
        };
        return controller;
    }

    private static StoreMembershipsController CreateStoreMembershipsController(
        AppDbContext context,
        int storeId,
        string role)
    {
        var controller = new StoreMembershipsController(context);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("StoreId", storeId.ToString()),
                    new Claim("StoreRole", role)
                ], "Bearer"))
            }
        };
        return controller;
    }

    private static SuperAdminController CreateSuperAdminController(
        AppDbContext context,
        int actorId)
    {
        var controller = new SuperAdminController(context);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, actorId.ToString()),
                    new Claim(ClaimTypes.Role, GlobalUserRole.PlatformAdmin)
                ], "Bearer"))
            }
        };
        return controller;
    }

    private static CustomersController CreateCustomersController(
        AppDbContext context,
        int storeId,
        int userId,
        string role = "Admin")
    {
        var storeContext = new StoreContext { StoreId = storeId };
        var controller = new CustomersController(
            context,
            new NotificationEventService(context, storeContext),
            storeContext);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("UserId", userId.ToString()),
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim("StoreId", storeId.ToString()),
                    new Claim("StoreRole", role),
                    new Claim(ClaimTypes.Role, role),
                    new Claim(ClaimTypes.Role, "User")
                ], "Bearer"))
            }
        };
        return controller;
    }

    private static Sale CreateSale(
        int storeId,
        int customerId,
        string billNo,
        decimal totalAmount,
        decimal paidAmount,
        decimal remainingAmount)
    {
        return new Sale
        {
            StoreId = storeId,
            CustomerId = customerId,
            BillNo = billNo,
            GrandTotal = totalAmount,
            PaidAmount = paidAmount,
            RemainingAmount = remainingAmount,
            PaymentMode = "Cash",
            CreatedAt = DateTime.UtcNow
        };
    }

    private static IConfiguration CreateConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-signing-key-with-at-least-32-bytes",
                ["Jwt:Issuer"] = "ShopAPI.Tests",
                ["Jwt:Audience"] = "ShopAPI.Tests"
            })
            .Build();
    }

    private static AuthController CreateAuthController(AppDbContext context)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-signing-key-with-at-least-32-bytes",
                ["Jwt:Issuer"] = "ShopAPI.Tests",
                ["Jwt:Audience"] = "ShopAPI.Tests"
            })
            .Build();
        return new AuthController(
            context,
            new StoreContext(),
            new AuthTokenService(context, configuration));
    }

    private static ClaimsPrincipal CreatePrincipal(int? userId)
    {
        if (userId is null)
        {
            return new ClaimsPrincipal(new ClaimsIdentity());
        }

        return new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("UserId", userId.Value.ToString()),
            new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString())
        ], "Bearer"));
    }
}

using System.Net;
using System.Security.Claims;
using System.Data.Common;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopAPI.Controllers;
using ShopAPI.Data;
using ShopAPI.Middleware;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class ProductReservationFlowTests
{
    [Fact]
    public void ReservationPushPayloadIdentifiesReservationAndNotificationType()
    {
        var notification = new Notification
        {
            StoreId = 4,
            EventKey = "product-reservation:42:ready",
            NotificationType = "reservation",
            ReservationId = 42,
            RequestId = 73
        };

        var payload = NotificationPushPayload.Create(notification, notificationId: 7);

        Assert.Equal("reservation", payload["type"]);
        Assert.Equal("reservation", payload["notificationType"]);
        Assert.Equal("42", payload["reservationId"]);
        Assert.Equal("73", payload["requestId"]);
        Assert.Equal("4", payload["storeId"]);
        Assert.Equal("7", payload["notificationId"]);
    }

    [Fact]
    public async Task NotificationsAreRecipientAndTenantScopedAndCanBeRead()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var (shopkeeperId, customerId, staffId) = await SeedAsync(connection);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        int unjoinedCustomerId;
        int storeAdminId;
        await using (var db = new AppDbContext(options, new StoreContext()))
        {
            var unjoinedCustomer = CreateUser(
                "unjoined-customer@example.com",
                "Unjoined Customer");
            var storeAdmin = CreateUser(
                "store-admin@example.com",
                "Store Admin");
            db.Users.AddRange(unjoinedCustomer, storeAdmin);
            await db.SaveChangesAsync();
            unjoinedCustomerId = unjoinedCustomer.Id;
            storeAdminId = storeAdmin.Id;
            db.StoreMemberships.Add(new StoreMembership
            {
                UserId = storeAdminId,
                StoreId = 1,
                Role = StoreRole.Admin,
                Status = MembershipStatus.Active
            });
            await db.SaveChangesAsync();
        }

        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var unauthenticatedNotifications = await client.GetAsync(
            "/api/notification/my");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticatedNotifications.StatusCode);

        foreach (var (userId, storeId, token) in new[]
                 {
                     (shopkeeperId, 1, "owner-token-12345678901234567890"),
                     (staffId, 1, "staff-token-12345678901234567890"),
                     (staffId, 2, "manager-token-12345678901234567890"),
                     (storeAdminId, 1, "admin-token-12345678901234567890")
                 })
        {
            using var registerToken = await SendAsync(
                client,
                HttpMethod.Post,
                "/api/device-tokens/register",
                userId,
                storeId,
                JsonSerializer.Serialize(new { token }));
            Assert.True(
                registerToken.StatusCode == HttpStatusCode.OK,
                await registerToken.Content.ReadAsStringAsync());
        }

        using var productRequestResponse = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/ProductRequest",
            customerId,
            json: JsonSerializer.Serialize(new
            {
                productName = "Amul Cheese",
                description = "200 g pack",
                quantity = 2
            }));
        Assert.Equal(HttpStatusCode.OK, productRequestResponse.StatusCode);
        using var productRequestJson = await JsonDocument.ParseAsync(
            await productRequestResponse.Content.ReadAsStreamAsync());
        var requestId = productRequestJson.RootElement.GetProperty("requestId").GetInt32();

        using var reservationResponse = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddHours(2),
            "Amul Butter");
        Assert.Equal(HttpStatusCode.Created, reservationResponse.StatusCode);
        using var reservationJson = await JsonDocument.ParseAsync(
            await reservationResponse.Content.ReadAsStreamAsync());
        var reservationId = reservationJson.RootElement.GetProperty("id").GetInt32();

        using var joinRequestResponse = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/stores/2/join-request",
            unjoinedCustomerId,
            storeId: 2);
        Assert.Equal(HttpStatusCode.Created, joinRequestResponse.StatusCode);
        using var joinRequestJson = await JsonDocument.ParseAsync(
            await joinRequestResponse.Content.ReadAsStreamAsync());
        var joinRequestId = joinRequestJson.RootElement
            .GetProperty("requestId")
            .GetInt32();

        using var approveRequest = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/ProductRequest/approve/{requestId}",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, approveRequest.StatusCode);

        using var rejectedProductRequestResponse = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/ProductRequest",
            customerId,
            json: JsonSerializer.Serialize(new
            {
                productName = "Amul Milk",
                description = "1 litre",
                quantity = 1
            }));
        Assert.Equal(HttpStatusCode.OK, rejectedProductRequestResponse.StatusCode);
        using var rejectedProductRequestJson = await JsonDocument.ParseAsync(
            await rejectedProductRequestResponse.Content.ReadAsStreamAsync());
        var rejectedRequestId = rejectedProductRequestJson.RootElement
            .GetProperty("requestId")
            .GetInt32();

        using var rejectRequest = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/ProductRequest/reject/{rejectedRequestId}",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, rejectRequest.StatusCode);

        using var shopNotificationsResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/notification/my",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, shopNotificationsResponse.StatusCode);
        using var shopNotifications = await JsonDocument.ParseAsync(
            await shopNotificationsResponse.Content.ReadAsStreamAsync());
        var shopNotificationList = shopNotifications.RootElement.EnumerateArray().ToList();
        Assert.Contains(
            shopNotificationList,
            notification =>
                notification.GetProperty("type").GetString() == "product_request" &&
                notification.GetProperty("requestId").GetInt32() == requestId);
        var ownerProductNotification = shopNotificationList.Single(notification =>
            notification.GetProperty("type").GetString() == "product_request" &&
            notification.GetProperty("requestId").GetInt32() == requestId);
        Assert.Equal("New product request", ownerProductNotification.GetProperty("title").GetString());
        Assert.Equal(1, ownerProductNotification.GetProperty("storeId").GetInt32());
        Assert.False(ownerProductNotification.GetProperty("isRead").GetBoolean());
        Assert.Equal(
            JsonValueKind.Null,
            ownerProductNotification.GetProperty("readAtUtc").ValueKind);
        Assert.True(ownerProductNotification.TryGetProperty("createdAtUtc", out _));

        using var adminNotificationsResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/notification/my",
            storeAdminId);
        Assert.Equal(HttpStatusCode.OK, adminNotificationsResponse.StatusCode);
        using var adminNotifications = await JsonDocument.ParseAsync(
            await adminNotificationsResponse.Content.ReadAsStreamAsync());
        Assert.Contains(
            adminNotifications.RootElement.EnumerateArray(),
            notification =>
                notification.GetProperty("type").GetString() == "product_request" &&
                notification.GetProperty("requestId").GetInt32() == requestId);

        using var staffNotificationsResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/notification/my",
            staffId);
        Assert.Equal(HttpStatusCode.OK, staffNotificationsResponse.StatusCode);
        using var staffNotifications = await JsonDocument.ParseAsync(
            await staffNotificationsResponse.Content.ReadAsStreamAsync());
        Assert.DoesNotContain(
            staffNotifications.RootElement.EnumerateArray(),
            notification => notification.GetProperty("type").GetString() == "product_request");
        Assert.Contains(
            staffNotifications.RootElement.EnumerateArray(),
            notification =>
                notification.GetProperty("reservationId").GetInt32() == reservationId);

        using var customerNotificationsResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/notification/my",
            customerId);
        Assert.Equal(HttpStatusCode.OK, customerNotificationsResponse.StatusCode);
        using var customerNotifications = await JsonDocument.ParseAsync(
            await customerNotificationsResponse.Content.ReadAsStreamAsync());
        var acceptedProductRequestNotification = customerNotifications.RootElement
            .EnumerateArray()
            .Single(notification =>
                notification.GetProperty("requestId").GetInt32() == requestId);
        Assert.Equal(
            "Product request accepted",
            acceptedProductRequestNotification.GetProperty("title").GetString());
        Assert.Contains(
            customerNotifications.RootElement.EnumerateArray(),
            notification =>
                notification.GetProperty("requestId").GetInt32() == rejectedRequestId &&
                notification.GetProperty("title").GetString() == "Product request rejected");

        using var otherStoreNotificationsResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/notification/my",
            staffId,
            storeId: 2);
        Assert.Equal(HttpStatusCode.OK, otherStoreNotificationsResponse.StatusCode);
        using var otherStoreNotifications = await JsonDocument.ParseAsync(
            await otherStoreNotificationsResponse.Content.ReadAsStreamAsync());
        var joinNotification = Assert.Single(otherStoreNotifications.RootElement.EnumerateArray());
        Assert.Equal("shop_join_request", joinNotification.GetProperty("type").GetString());
        Assert.Equal(joinRequestId, joinNotification.GetProperty("requestId").GetInt32());
        Assert.Equal(2, joinNotification.GetProperty("storeId").GetInt32());

        using var crossTenantNotifications = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/notification/my",
            shopkeeperId,
            storeId: 2);
        Assert.Equal(HttpStatusCode.Forbidden, crossTenantNotifications.StatusCode);

        using var foreignRead = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/notification/read/{acceptedProductRequestNotification.GetProperty("id").GetInt32()}",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.NotFound, foreignRead.StatusCode);

        var ownerNotificationId = ownerProductNotification.GetProperty("id").GetInt32();
        using var markOneRead = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/notification/read/{ownerNotificationId}",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, markOneRead.StatusCode);

        using var markRemainingRead = await SendAsync(
            client,
            HttpMethod.Put,
            "/api/notification/read",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, markRemainingRead.StatusCode);
        using var readResult = await JsonDocument.ParseAsync(
            await markRemainingRead.Content.ReadAsStreamAsync());
        Assert.Equal(2, readResult.RootElement.GetProperty("updatedCount").GetInt32());

        using var readNotificationsResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/notification/my",
            shopkeeperId);
        using var readNotifications = await JsonDocument.ParseAsync(
            await readNotificationsResponse.Content.ReadAsStreamAsync());
        Assert.All(
            readNotifications.RootElement.EnumerateArray(),
            notification =>
            {
                Assert.True(notification.GetProperty("isRead").GetBoolean());
                Assert.NotEqual(
                    JsonValueKind.Null,
                    notification.GetProperty("readAtUtc").ValueKind);
            });

        await using (var db = new AppDbContext(options, new StoreContext()))
        {
            var productRequestEventKey =
                $"product-request:{requestId}:created:{shopkeeperId}";
            var productNotification = await db.Notifications
                .IgnoreQueryFilters()
                .SingleAsync(notification =>
                    notification.StoreId == 1 &&
                    notification.UserId == shopkeeperId &&
                    notification.RequestId == requestId &&
                    notification.EventKey == productRequestEventKey);
            var productOutboxRecipients = await db.NotificationOutboxMessages
                .Include(message => message.DeviceToken)
                .Where(message => message.NotificationId == productNotification.Id)
                .Select(message => message.DeviceToken!.UserId)
                .ToListAsync();
            Assert.Equal(new[] { shopkeeperId }, productOutboxRecipients);

            var reservationNotifications = await db.Notifications
                .IgnoreQueryFilters()
                .Where(notification =>
                    notification.StoreId == 1 &&
                    notification.ReservationId == reservationId &&
                    notification.EventKey!.Contains(":created:"))
                .ToListAsync();
            Assert.Equal(3, reservationNotifications.Count);
            Assert.Equal(
                new[] { shopkeeperId, staffId, storeAdminId }.OrderBy(id => id),
                reservationNotifications
                    .Select(notification => notification.UserId!.Value)
                    .Distinct()
                    .OrderBy(id => id));
            foreach (var reservationNotification in reservationNotifications)
            {
                var reservationOutboxRecipients = await db.NotificationOutboxMessages
                    .Include(message => message.DeviceToken)
                    .Where(message => message.NotificationId == reservationNotification.Id)
                    .Select(message => message.DeviceToken!.UserId)
                    .ToListAsync();
                Assert.NotEmpty(reservationOutboxRecipients);
                Assert.All(
                    reservationOutboxRecipients,
                    recipientId => Assert.Equal(
                        reservationNotification.UserId,
                        recipientId));
            }
        }
    }

    [Fact]
    public async Task CustomerCanRequestReservationAndShopkeeperSeesIt()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var (shopkeeperId, customerId, secondShopkeeperId) = await SeedAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();
        var requestedPickupAt = DateTimeOffset.UtcNow
            .AddHours(2)
            .ToOffset(TimeSpan.FromHours(5.5));

        using var unauthenticated = await client.GetAsync("/api/product-reservations/my");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        using var createResponse = await CreateReservationAsync(
            client,
            customerId,
            requestedPickupAt,
            "Amul Butter",
            quantity: 2);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createResponse.Headers.Location);
        using var created = await JsonDocument.ParseAsync(
            await createResponse.Content.ReadAsStreamAsync());
        var reservationId = created.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("Pending", created.RootElement.GetProperty("status").GetString());
        var returnedPickupAt = created.RootElement
            .GetProperty("requestedPickupAt")
            .GetDateTimeOffset();
        Assert.Equal(
            requestedPickupAt.ToUniversalTime(),
            returnedPickupAt.ToUniversalTime());
        Assert.Equal(TimeSpan.Zero, returnedPickupAt.Offset);

        using var customerReservations = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-reservations/my",
            customerId);
        Assert.Equal(HttpStatusCode.OK, customerReservations.StatusCode);
        using var customerList = await JsonDocument.ParseAsync(
            await customerReservations.Content.ReadAsStreamAsync());
        Assert.Equal(
            reservationId,
            customerList.RootElement[0].GetProperty("id").GetInt32());

        using var shopReservations = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-reservations/shop",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, shopReservations.StatusCode);
        using var shopList = await JsonDocument.ParseAsync(
            await shopReservations.Content.ReadAsStreamAsync());
        Assert.Equal(
            "Customer",
            shopList.RootElement[0].GetProperty("customerName").GetString());

        using var customerCannotSeeShopQueue = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-reservations/shop",
            customerId);
        Assert.Equal(HttpStatusCode.Forbidden, customerCannotSeeShopQueue.StatusCode);

        using var secondShopReservations = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-reservations/shop",
            secondShopkeeperId,
            storeId: 2);
        Assert.Equal(HttpStatusCode.OK, secondShopReservations.StatusCode);
        using var secondShopList = await JsonDocument.ParseAsync(
            await secondShopReservations.Content.ReadAsStreamAsync());
        Assert.Empty(secondShopList.RootElement.EnumerateArray());

        using var customerSecondShopReservations = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-reservations/my",
            customerId,
            storeId: 2);
        Assert.Equal(HttpStatusCode.OK, customerSecondShopReservations.StatusCode);
        using var customerSecondShopList = await JsonDocument.ParseAsync(
            await customerSecondShopReservations.Content.ReadAsStreamAsync());
        Assert.Empty(customerSecondShopList.RootElement.EnumerateArray());

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AppDbContext(options, new StoreContext { StoreId = 1 });
        Assert.True(await db.Notifications.AnyAsync(
            notification => notification.UserId == shopkeeperId));
    }

    [Fact]
    public async Task ShopkeeperCanOnlyUseAllowedReservationTransitions()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var (shopkeeperId, customerId, secondShopkeeperId) = await SeedAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var pendingResponse = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddHours(2),
            "Tea");
        Assert.Equal(HttpStatusCode.Created, pendingResponse.StatusCode);
        using var pendingJson = await JsonDocument.ParseAsync(
            await pendingResponse.Content.ReadAsStreamAsync());
        var pendingId = pendingJson.RootElement.GetProperty("id").GetInt32();

        using var readyWhilePending = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{pendingId}/ready",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.Conflict, readyWhilePending.StatusCode);

        using var anotherShopCannotUpdate = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{pendingId}/ready",
            secondShopkeeperId,
            storeId: 2);
        Assert.Equal(HttpStatusCode.Forbidden, anotherShopCannotUpdate.StatusCode);

        var estimatedReadyAt = DateTimeOffset.UtcNow
            .AddHours(1)
            .ToOffset(TimeSpan.FromHours(5.5));
        using var acceptedResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{pendingId}/accept",
            shopkeeperId,
            json: JsonSerializer.Serialize(new { estimatedReadyAt }));
        Assert.Equal(HttpStatusCode.OK, acceptedResponse.StatusCode);
        using var acceptedJson = await JsonDocument.ParseAsync(
            await acceptedResponse.Content.ReadAsStreamAsync());
        Assert.Equal("Accepted", acceptedJson.RootElement.GetProperty("status").GetString());
        var returnedEstimatedReadyAt = acceptedJson.RootElement
            .GetProperty("estimatedReadyAt")
            .GetDateTimeOffset();
        Assert.Equal(
            estimatedReadyAt.ToUniversalTime(),
            returnedEstimatedReadyAt.ToUniversalTime());
        Assert.Equal(TimeSpan.Zero, returnedEstimatedReadyAt.Offset);

        using var acceptAgain = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{pendingId}/accept",
            shopkeeperId,
            json: JsonSerializer.Serialize(new { estimatedReadyAt }));
        Assert.Equal(HttpStatusCode.Conflict, acceptAgain.StatusCode);

        using var rejectAccepted = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{pendingId}/reject",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.Conflict, rejectAccepted.StatusCode);

        using var readyResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{pendingId}/ready",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, readyResponse.StatusCode);
        using var readyJson = await JsonDocument.ParseAsync(
            await readyResponse.Content.ReadAsStreamAsync());
        Assert.Equal("Ready", readyJson.RootElement.GetProperty("status").GetString());

        using var readyAgain = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{pendingId}/ready",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.Conflict, readyAgain.StatusCode);

        using var secondPending = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddHours(3),
            "Coffee");
        using var secondPendingJson = await JsonDocument.ParseAsync(
            await secondPending.Content.ReadAsStreamAsync());
        var secondPendingId = secondPendingJson.RootElement.GetProperty("id").GetInt32();

        using var rejectedResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{secondPendingId}/reject",
            shopkeeperId,
            json: JsonSerializer.Serialize(new { reason = "Out of stock" }));
        Assert.Equal(HttpStatusCode.OK, rejectedResponse.StatusCode);
        using var rejectedJson = await JsonDocument.ParseAsync(
            await rejectedResponse.Content.ReadAsStreamAsync());
        Assert.Equal("Rejected", rejectedJson.RootElement.GetProperty("status").GetString());
        Assert.Equal("Out of stock", rejectedJson.RootElement.GetProperty("reason").GetString());

        using var acceptRejected = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{secondPendingId}/accept",
            shopkeeperId,
            json: JsonSerializer.Serialize(new { estimatedReadyAt }));
        Assert.Equal(HttpStatusCode.Conflict, acceptRejected.StatusCode);

        using var readyRejected = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{secondPendingId}/ready",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.Conflict, readyRejected.StatusCode);

        using var rejectAgain = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{secondPendingId}/reject",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.Conflict, rejectAgain.StatusCode);

        using var noReasonPending = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddHours(4),
            "Bread");
        using var noReasonPendingJson = await JsonDocument.ParseAsync(
            await noReasonPending.Content.ReadAsStreamAsync());
        var noReasonPendingId = noReasonPendingJson.RootElement.GetProperty("id").GetInt32();

        using var rejectedWithoutBody = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{noReasonPendingId}/reject",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, rejectedWithoutBody.StatusCode);
        using var rejectedWithoutBodyJson = await JsonDocument.ParseAsync(
            await rejectedWithoutBody.Content.ReadAsStreamAsync());
        Assert.Equal(
            JsonValueKind.Null,
            rejectedWithoutBodyJson.RootElement.GetProperty("reason").ValueKind);

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AppDbContext(options, new StoreContext { StoreId = 1 });
        Assert.True(await db.Notifications.AnyAsync(
            notification =>
                notification.UserId == customerId &&
                notification.Message.Contains("was accepted")));
        Assert.True(await db.Notifications.AnyAsync(
            notification =>
                notification.UserId == customerId &&
                notification.Message.Contains("ready for pickup")));
        Assert.True(await db.Notifications.AnyAsync(
            notification =>
                notification.UserId == customerId &&
                notification.Message.Contains("was declined")));
        var reservationNotifications = await db.Notifications
            .Where(notification => notification.UserId == customerId)
            .ToListAsync();
        Assert.All(
            reservationNotifications,
            notification =>
            {
                Assert.Equal("reservation", notification.NotificationType);
                Assert.NotNull(notification.ReservationId);
            });
        Assert.Contains(
            reservationNotifications,
            notification => notification.ReservationId == pendingId);
    }

    [Fact]
    public async Task CreateRejectsInvalidInputAndNonCustomerRoles()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var (shopkeeperId, customerId, _) = await SeedAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var emptyName = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddHours(1),
            " ");
        Assert.Equal(HttpStatusCode.BadRequest, emptyName.StatusCode);

        using var pastPickup = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddMinutes(-1),
            "Milk");
        Assert.Equal(HttpStatusCode.BadRequest, pastPickup.StatusCode);

        using var invalidQuantity = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddHours(1),
            "Milk",
            quantity: 0);
        Assert.Equal(HttpStatusCode.BadRequest, invalidQuantity.StatusCode);

        using var invalidEstimatedReadyAt = await SendAsync(
            client,
            HttpMethod.Put,
            "/api/product-reservations/1/accept",
            shopkeeperId,
            json: JsonSerializer.Serialize(new
            {
                estimatedReadyAt = DateTimeOffset.UtcNow.AddMinutes(-1)
            }));
        Assert.Equal(HttpStatusCode.BadRequest, invalidEstimatedReadyAt.StatusCode);

        using var shopkeeperCreate = await CreateReservationAsync(
            client,
            shopkeeperId,
            DateTimeOffset.UtcNow.AddHours(1),
            "Milk");
        Assert.Equal(HttpStatusCode.Forbidden, shopkeeperCreate.StatusCode);
    }

    [Fact]
    public async Task StaffCanConfirmPickupOnlyOnceAndPickupDetailsAppearInBothLists()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var (shopkeeperId, customerId, staffId) = await SeedAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var createResponse = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddHours(2),
            "Tea");
        using var created = await JsonDocument.ParseAsync(
            await createResponse.Content.ReadAsStreamAsync());
        var reservationId = created.RootElement.GetProperty("id").GetInt32();

        using var acceptResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/accept",
            shopkeeperId,
            json: JsonSerializer.Serialize(new
            {
                estimatedReadyAt = DateTimeOffset.UtcNow.AddHours(1)
            }));
        Assert.Equal(HttpStatusCode.OK, acceptResponse.StatusCode);

        using var readyResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/ready",
            shopkeeperId);
        Assert.Equal(HttpStatusCode.OK, readyResponse.StatusCode);

        using var customerCannotConfirmPickup = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/picked-up",
            customerId,
            json: JsonSerializer.Serialize(new
            {
                pickedUpByName = "Collector",
                deliveredByName = "Deliverer"
            }));
        Assert.Equal(HttpStatusCode.Forbidden, customerCannotConfirmPickup.StatusCode);

        using var anotherShopCannotConfirmPickup = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/picked-up",
            staffId,
            storeId: 2,
            json: JsonSerializer.Serialize(new
            {
                pickedUpByName = "Collector",
                deliveredByName = "Deliverer"
            }));
        Assert.Equal(HttpStatusCode.Forbidden, anotherShopCannotConfirmPickup.StatusCode);

        using var unauthenticatedPickup = await client.PutAsync(
            $"/api/product-reservations/{reservationId}/picked-up",
            new StringContent(
                JsonSerializer.Serialize(new
                {
                    pickedUpByName = "Collector",
                    deliveredByName = "Deliverer"
                }),
                Encoding.UTF8,
                "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticatedPickup.StatusCode);

        using var staffCanViewShopReservations = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-reservations/shop",
            staffId);
        Assert.Equal(HttpStatusCode.OK, staffCanViewShopReservations.StatusCode);

        using var pickupResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/picked-up",
            staffId,
            json: JsonSerializer.Serialize(new
            {
                pickedUpByName = "   ",
                deliveredByName = "Deliverer"
            }));
        Assert.Equal(HttpStatusCode.BadRequest, pickupResponse.StatusCode);
        using var validationErrors = await JsonDocument.ParseAsync(
            await pickupResponse.Content.ReadAsStreamAsync());
        Assert.True(validationErrors.RootElement.TryGetProperty("errors", out _));

        using var missingNameResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/picked-up",
            staffId,
            json: JsonSerializer.Serialize(new { pickedUpByName = "Collector" }));
        Assert.Equal(HttpStatusCode.BadRequest, missingNameResponse.StatusCode);

        using var emptyDeliveredByNameResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/picked-up",
            staffId,
            json: JsonSerializer.Serialize(new
            {
                pickedUpByName = "Collector",
                deliveredByName = " "
            }));
        Assert.Equal(HttpStatusCode.BadRequest, emptyDeliveredByNameResponse.StatusCode);

        using var validPickupResponse = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/picked-up",
            staffId,
            json: JsonSerializer.Serialize(new
            {
                pickedUpByName = "  Person Who Collected  ",
                deliveredByName = "  Person Who Delivered  "
            }));
        Assert.Equal(HttpStatusCode.OK, validPickupResponse.StatusCode);
        using var pickup = await JsonDocument.ParseAsync(
            await validPickupResponse.Content.ReadAsStreamAsync());
        var result = pickup.RootElement;
        Assert.Equal("PickedUp", result.GetProperty("status").GetString());
        Assert.Equal("Customer", result.GetProperty("customerName").GetString());
        Assert.Equal(
            "Person Who Collected",
            result.GetProperty("pickedUpByName").GetString());
        Assert.Equal(
            "Person Who Delivered",
            result.GetProperty("deliveredByName").GetString());
        var pickedUpAt = result.GetProperty("pickedUpAtUtc").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, pickedUpAt.Offset);
        Assert.InRange(
            pickedUpAt,
            DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddMinutes(1));

        using var duplicateConfirmation = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{reservationId}/picked-up",
            shopkeeperId,
            json: JsonSerializer.Serialize(new
            {
                pickedUpByName = "Collector",
                deliveredByName = "Deliverer"
            }));
        Assert.Equal(HttpStatusCode.Conflict, duplicateConfirmation.StatusCode);

        foreach (var (path, userId) in new[]
                 {
                     ("/api/product-reservations/my", customerId),
                     ("/api/product-reservations/shop", staffId)
                 })
        {
            using var listResponse = await SendAsync(
                client,
                HttpMethod.Get,
                path,
                userId);
            Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
            using var list = await JsonDocument.ParseAsync(
                await listResponse.Content.ReadAsStreamAsync());
            var reservation = list.RootElement.EnumerateArray()
                .Single(item => item.GetProperty("id").GetInt32() == reservationId);
            Assert.Equal("Customer", reservation.GetProperty("customerName").GetString());
            Assert.Equal("PickedUp", reservation.GetProperty("status").GetString());
            Assert.Equal(
                "Person Who Collected",
                reservation.GetProperty("pickedUpByName").GetString());
            Assert.Equal(
                "Person Who Delivered",
                reservation.GetProperty("deliveredByName").GetString());
            Assert.Equal(
                pickedUpAt,
                reservation.GetProperty("pickedUpAtUtc").GetDateTimeOffset());
        }

        using var pickupNotificationsResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/notification/my",
            customerId);
        Assert.Equal(HttpStatusCode.OK, pickupNotificationsResponse.StatusCode);
        using var pickupNotifications = await JsonDocument.ParseAsync(
            await pickupNotificationsResponse.Content.ReadAsStreamAsync());
        Assert.Contains(
            pickupNotifications.RootElement.EnumerateArray(),
            notification =>
                notification.GetProperty("reservationId").GetInt32() == reservationId &&
                notification.GetProperty("title").GetString() == "Reservation picked up");

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using (var db = new AppDbContext(options, new StoreContext { StoreId = 1 }))
        {
            var reservation = await db.ProductReservations
                .SingleAsync(item => item.Id == reservationId);
            Assert.Equal("Person Who Collected", reservation.PickedUpByName);
            Assert.Equal("Person Who Delivered", reservation.DeliveredByName);
            Assert.NotEqual("Second Shopkeeper", reservation.PickedUpByName);
        }

        using var pendingResponse = await CreateReservationAsync(
            client,
            customerId,
            DateTimeOffset.UtcNow.AddHours(3),
            "Coffee");
        using var pending = await JsonDocument.ParseAsync(
            await pendingResponse.Content.ReadAsStreamAsync());
        using var invalidTransition = await SendAsync(
            client,
            HttpMethod.Put,
            $"/api/product-reservations/{pending.RootElement.GetProperty("id").GetInt32()}/picked-up",
            staffId,
            json: JsonSerializer.Serialize(new
            {
                pickedUpByName = "Collector",
                deliveredByName = "Deliverer"
            }));
        Assert.Equal(HttpStatusCode.Conflict, invalidTransition.StatusCode);
    }

    private static async Task<(int ShopkeeperId, int CustomerId, int SecondShopkeeperId)> SeedAsync(
        SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AppDbContext(options, new StoreContext());
        await db.Database.EnsureCreatedAsync();

        var shopkeeper = CreateUser("shopkeeper@example.com", "Shopkeeper");
        var customer = CreateUser("customer@example.com", "Customer");
        var secondShopkeeper = CreateUser("second-shopkeeper@example.com", "Second Shopkeeper");
        db.Users.AddRange(shopkeeper, customer, secondShopkeeper);
        await db.SaveChangesAsync();

        db.Stores.AddRange(
            new Store
            {
                Id = 1,
                Name = "Test Shop",
                Code = "test",
                StoreName = "Test Shop",
                StoreCode = "TEST",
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

        db.StoreMemberships.AddRange(
            new StoreMembership
            {
                UserId = shopkeeper.Id,
                StoreId = 1,
                Role = StoreRole.ShopOwner,
                Status = MembershipStatus.Active
            },
            new StoreMembership
            {
                UserId = customer.Id,
                StoreId = 1,
                Role = StoreRole.Customer,
                Status = MembershipStatus.Active
            },
            new StoreMembership
            {
                UserId = secondShopkeeper.Id,
                StoreId = 1,
                Role = StoreRole.Staff,
                Status = MembershipStatus.Active
            },
            new StoreMembership
            {
                UserId = secondShopkeeper.Id,
                StoreId = 2,
                Role = StoreRole.ShopOwner,
                Status = MembershipStatus.Active
            },
            new StoreMembership
            {
                UserId = customer.Id,
                StoreId = 2,
                Role = StoreRole.Customer,
                Status = MembershipStatus.Active
            });
        await db.SaveChangesAsync();

        return (shopkeeper.Id, customer.Id, secondShopkeeper.Id);
    }

    private static User CreateUser(string email, string name)
    {
        return new User
        {
            Name = name,
            Email = email,
            PasswordHash = "test-hash",
            Password = "test-hash",
            IsActive = true
        };
    }

    private static async Task<WebApplication> CreateAppAsync(SqliteConnection connection)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(ProductReservationsController).Assembly);
        builder.Services.AddScoped<StoreContext>();
        builder.Services.AddScoped<NotificationEventService>();
        builder.Services.AddScoped<AuthTokenService>();
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(connection).AddInterceptors(new SqliteForUpdateInterceptor()));
        builder.Services
            .AddAuthentication("ProductReservationTest")
            .AddScheme<AuthenticationSchemeOptions, ProductReservationTestAuthHandler>(
                "ProductReservationTest",
                _ => { });
        builder.Services.AddAuthorization();

        var app = builder.Build();
        app.UseRouting();
        app.UseAuthentication();
        app.UseMiddleware<StoreAccessMiddleware>();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static Task<HttpResponseMessage> CreateReservationAsync(
        HttpClient client,
        int userId,
        DateTimeOffset requestedPickupAt,
        string productName,
        int quantity = 1)
    {
        return SendAsync(
            client,
            HttpMethod.Post,
            "/api/product-reservations",
            userId,
            json: JsonSerializer.Serialize(new
            {
                productName,
                quantity,
                requestedPickupAt,
                note = (string?)null
            }));
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        int userId,
        int storeId = 1,
        string? json = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }
        AddIdentity(request, userId);
        request.Headers.Add("X-Store-Id", storeId.ToString());
        return client.SendAsync(request);
    }

    private static void AddIdentity(HttpRequestMessage request, int userId)
    {
        request.Headers.Add("X-Test-User-Id", userId.ToString());
    }

    private sealed class SqliteForUpdateInterceptor : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            command.CommandText = command.CommandText.Replace(
                " FOR UPDATE",
                string.Empty,
                StringComparison.OrdinalIgnoreCase);
            return ValueTask.FromResult(result);
        }
    }

    private sealed class ProductReservationTestAuthHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public ProductReservationTestAuthHandler(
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

using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopAPI.Controllers;
using ShopAPI.Data;
using ShopAPI.Middleware;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class ProductCatalogAndBulkProductTests
{
    [Fact]
    public async Task CatalogSearchMatchesEnglishAndMarathiAndReturnsStableIds()
    {
        await using var connection = await CreateConnectionAsync();
        var (adminId, _, _) = await SeedAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var englishResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-catalog?search=RICE",
            adminId,
            storeId: 1);
        Assert.Equal(HttpStatusCode.OK, englishResponse.StatusCode);
        using var englishJson = await JsonDocument.ParseAsync(
            await englishResponse.Content.ReadAsStreamAsync());
        var englishItems = englishJson.RootElement.GetProperty("items")
            .EnumerateArray()
            .ToArray();
        Assert.Contains(englishItems, item =>
            item.GetProperty("id").GetInt32() == 1 &&
            item.GetProperty("englishName").GetString() == "Rice" &&
            item.GetProperty("marathiName").GetString() == "तांदूळ");
        Assert.Contains(englishItems, item => item.GetProperty("id").GetInt32() == 6);
        Assert.All(englishItems, item =>
        {
            var imageUrl = item.GetProperty("imageUrl").GetString();
            Assert.False(string.IsNullOrWhiteSpace(imageUrl));
            Assert.True(Uri.TryCreate(imageUrl, UriKind.Absolute, out _));
        });

        using var marathiResponse = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-catalog?search=तांदूळ",
            adminId,
            storeId: 1);
        Assert.Equal(HttpStatusCode.OK, marathiResponse.StatusCode);
        using var marathiJson = await JsonDocument.ParseAsync(
            await marathiResponse.Content.ReadAsStreamAsync());
        var marathiItem = Assert.Single(
            marathiJson.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(1, marathiItem.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task CatalogReturnsTwoHundredSeededImagesAndEnforcesPageSizeLimit()
    {
        await using var connection = await CreateConnectionAsync();
        var (adminId, _, _) = await SeedAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-catalog?page=1&pageSize=200",
            adminId,
            storeId: 1);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync());
        var root = json.RootElement;
        Assert.Equal(200, root.GetProperty("totalCount").GetInt32());
        var items = root.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(200, items.Length);
        Assert.Equal(200, items.Select(item => item.GetProperty("imageUrl").GetString())
            .Distinct(StringComparer.Ordinal)
            .Count());
        var assetsDirectory = GetCatalogAssetsDirectory();
        var photoHashes = new List<string>();
        Assert.All(items, item =>
        {
            var imageUrl = item.GetProperty("imageUrl").GetString();
            Assert.True(Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri));
            var extension = Path.GetExtension(uri!.AbsolutePath);
            Assert.Contains(extension, new[] { ".jpg", ".svg" });
            var id = item.GetProperty("id").GetInt32();
            Assert.EndsWith($"/{id:0000}{extension}", uri.AbsolutePath);
            Assert.True(File.Exists(Path.Combine(assetsDirectory, $"{id:0000}{extension}")));

            if (extension == ".jpg")
            {
                var imageBytes = File.ReadAllBytes(Path.Combine(
                    assetsDirectory,
                    $"{id:0000}.jpg"));
                photoHashes.Add(Convert.ToHexString(SHA256.HashData(imageBytes)));
                Assert.False(string.IsNullOrWhiteSpace(
                    item.GetProperty("imageAttribution").GetString()));
                var licenseUrl = item.GetProperty("imageLicenseUrl").GetString();
                if (!string.IsNullOrWhiteSpace(licenseUrl))
                {
                    Assert.True(Uri.TryCreate(licenseUrl, UriKind.Absolute, out _));
                }
                Assert.True(Uri.TryCreate(
                    item.GetProperty("imageSourceUrl").GetString(),
                    UriKind.Absolute,
                    out _));
            }
        });
        Assert.NotEmpty(photoHashes);
        Assert.Equal(
            photoHashes.Count,
            photoHashes.Distinct(StringComparer.Ordinal).Count());

        using var secondPage = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-catalog?page=2&pageSize=1",
            adminId,
            storeId: 1);
        Assert.Equal(HttpStatusCode.OK, secondPage.StatusCode);
        using var secondPageJson = await JsonDocument.ParseAsync(
            await secondPage.Content.ReadAsStreamAsync());
        Assert.Equal(
            2,
            Assert.Single(secondPageJson.RootElement.GetProperty("items")
                .EnumerateArray()).GetProperty("id").GetInt32());

        using var oversizedPage = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-catalog?pageSize=201",
            adminId,
            storeId: 1);
        Assert.Equal(HttpStatusCode.BadRequest, oversizedPage.StatusCode);

        using var zeroPageSize = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-catalog?pageSize=0",
            adminId,
            storeId: 1);
        Assert.Equal(HttpStatusCode.BadRequest, zeroPageSize.StatusCode);

        using var imageResponse = await client.GetAsync("/catalog/0001.svg");
        Assert.Equal(HttpStatusCode.OK, imageResponse.StatusCode);
        Assert.Equal("image/svg+xml", imageResponse.Content.Headers.ContentType?.MediaType);

        using var photoResponse = await client.GetAsync("/catalog/0001.jpg");
        Assert.Equal(HttpStatusCode.OK, photoResponse.StatusCode);
        Assert.Equal("image/jpeg", photoResponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CatalogAndBulkCreationRequireShopAuthorizationAndRespectTenantScope()
    {
        await using var connection = await CreateConnectionAsync();
        var (adminId, customerId, _) = await SeedAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        using var unauthenticated = await client.GetAsync("/api/product-catalog");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        using var missingStoreHeader = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-catalog",
            adminId,
            storeId: null);
        Assert.Equal(HttpStatusCode.BadRequest, missingStoreHeader.StatusCode);

        using var inaccessibleShop = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/product-catalog",
            adminId,
            storeId: 2);
        Assert.Equal(HttpStatusCode.Forbidden, inaccessibleShop.StatusCode);

        using var customerBulkRequest = CreateBulkRequest(customerId, storeId: 1);
        using var customerBulkResponse = await client.SendAsync(customerBulkRequest);
        Assert.Equal(HttpStatusCode.Forbidden, customerBulkResponse.StatusCode);

        using var foreignCategoryRequest = CreateBulkRequest(
            adminId,
            storeId: 1,
            categoryId: 20);
        using var foreignCategoryResponse = await client.SendAsync(foreignCategoryRequest);
        Assert.Equal(HttpStatusCode.OK, foreignCategoryResponse.StatusCode);
        using var resultJson = await JsonDocument.ParseAsync(
            await foreignCategoryResponse.Content.ReadAsStreamAsync());
        var result = Assert.Single(
            resultJson.RootElement.GetProperty("results").EnumerateArray());
        Assert.False(result.GetProperty("success").GetBoolean());
        Assert.Equal("category_not_found", result.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task BulkCreateValidatesEachItemAllowsMissingImagesAndReturnsPartialResults()
    {
        await using var connection = await CreateConnectionAsync();
        var (adminId, _, _) = await SeedAsync(connection);
        await using var app = await CreateAppAsync(connection);
        using var client = app.GetTestClient();

        string? uploadedImagePath = null;
        try
        {
            using var content = new MultipartFormDataContent();
            AddProductFields(content, 0, "Rice (तांदूळ)", "12.50", "5", "10");
            AddProductFields(content, 1, "Tea", "8", "3", "10");
            AddProductFields(content, 2, "Invalid Price", "0", "1", "10");
            AddProductFields(content, 3, " ", "10", "1", "10");
            AddProductFields(content, 4, "Unknown Product", "10", "1", "10");
            AddProductFields(content, 5, "Milk", "15", "2", "10");
            content.Add(new StringContent("29"), "Products[5].ProductCatalogId");
            content.Add(
                new ByteArrayContent([0x01, 0x02, 0x03]),
                "Products[1].ProductImage",
                "tea.jpg");

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "/api/product/bulk")
            {
                Content = content
            };
            AddUserHeaders(request, adminId, storeId: 1);

            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync());
            var results = json.RootElement.GetProperty("results").EnumerateArray().ToArray();
            Assert.Equal(6, results.Length);
            Assert.True(results[0].GetProperty("success").GetBoolean());
            Assert.True(results[1].GetProperty("success").GetBoolean());
            Assert.False(results[2].GetProperty("success").GetBoolean());
            Assert.Equal("invalid_price", results[2].GetProperty("errorCode").GetString());
            Assert.False(results[3].GetProperty("success").GetBoolean());
            Assert.Equal(
                "invalid_product_name",
                results[3].GetProperty("errorCode").GetString());
            Assert.False(results[4].GetProperty("success").GetBoolean());
            Assert.Equal(
                "catalog_image_not_found",
                results[4].GetProperty("errorCode").GetString());
            Assert.True(results[5].GetProperty("success").GetBoolean());

            var firstProductId = results[0].GetProperty("productId").GetInt32();
            var secondProductId = results[1].GetProperty("productId").GetInt32();
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;
            await using var db = new AppDbContext(options, new StoreContext { StoreId = 1 });
            var noImageProduct = await db.Products.SingleAsync(
                product => product.Id == firstProductId);
            Assert.Equal(
                "https://shopapi-5amg.onrender.com/catalog/0001.jpg",
                noImageProduct.ProductImage);
            var catalogIdProduct = await db.Products.SingleAsync(
                product => product.Id == results[5].GetProperty("productId").GetInt32());
            Assert.Equal(
                "https://shopapi-5amg.onrender.com/catalog/0029.jpg",
                catalogIdProduct.ProductImage);

            var uploadedProduct = await db.Products.SingleAsync(
                product => product.Id == secondProductId);
            Assert.StartsWith("images/", uploadedProduct.ProductImage);
            var imageStorage = app.Services.GetRequiredService<ProductImageStorage>();
            uploadedImagePath = Path.Combine(
                imageStorage.RootPath,
                Path.GetFileName(uploadedProduct.ProductImage));
            Assert.True(File.Exists(uploadedImagePath));
            Assert.Equal(1, uploadedProduct.StoreId);
        }
        finally
        {
            if (uploadedImagePath is not null && File.Exists(uploadedImagePath))
            {
                File.Delete(uploadedImagePath);
            }
        }
    }

    private static async Task<WebApplication> CreateAppAsync(SqliteConnection connection)
    {
        var imageStoragePath = Path.Combine(
            Path.GetTempPath(),
            "ShopAPI.ProductCatalogAndBulkProductTests",
            Guid.NewGuid().ToString("N"));
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ProductCatalog:ImageBaseUrl"] = "https://shopapi-5amg.onrender.com/",
            ["ProductImages:StoragePath"] = imageStoragePath
        });
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(ProductController).Assembly);
        builder.Services.AddSingleton<ProductImageStorage>();
        builder.Services.AddScoped<StoreContext>();
        builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        builder.Services
            .AddAuthentication("ProductCatalogTest")
            .AddScheme<AuthenticationSchemeOptions, ProductCatalogTestAuthHandler>(
                "ProductCatalogTest",
                _ => { });
        builder.Services.AddAuthorization();

        var app = builder.Build();
        app.Lifetime.ApplicationStopped.Register(() =>
        {
            if (Directory.Exists(imageStoragePath))
            {
                Directory.Delete(imageStoragePath, recursive: true);
            }
        });
        app.UseRouting();
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(GetCatalogAssetsDirectory()),
            RequestPath = "/catalog"
        });
        app.UseAuthentication();
        app.UseMiddleware<StoreAccessMiddleware>();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    private static async Task<(int AdminId, int CustomerId, int OtherStoreAdminId)> SeedAsync(
        SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var firstStore = new Store
        {
            Id = 1,
            Name = "First Shop",
            Code = "first",
            StoreName = "First Shop",
            StoreCode = "FIRST",
            Status = StoreStatus.Approved
        };
        var secondStore = new Store
        {
            Id = 2,
            Name = "Second Shop",
            Code = "second",
            StoreName = "Second Shop",
            StoreCode = "SECOND",
            Status = StoreStatus.Approved
        };
        db.Stores.AddRange(firstStore, secondStore);
        await db.SaveChangesAsync();

        var admin = CreateUser("admin@example.com", 1);
        var customer = CreateUser("customer@example.com", 1);
        var otherStoreAdmin = CreateUser("other-admin@example.com", 2);
        db.Users.AddRange(admin, customer, otherStoreAdmin);
        await db.SaveChangesAsync();

        db.StoreMemberships.AddRange(
            new StoreMembership
            {
                UserId = admin.Id,
                StoreId = 1,
                Role = StoreRole.Admin,
                Status = MembershipStatus.Active,
                User = admin,
                Store = firstStore
            },
            new StoreMembership
            {
                UserId = customer.Id,
                StoreId = 1,
                Role = StoreRole.Customer,
                Status = MembershipStatus.Active,
                User = customer,
                Store = firstStore
            },
            new StoreMembership
            {
                UserId = otherStoreAdmin.Id,
                StoreId = 2,
                Role = StoreRole.Admin,
                Status = MembershipStatus.Active,
                User = otherStoreAdmin,
                Store = secondStore
            });
        db.Categories.AddRange(
            new Category { Id = 10, StoreId = 1, CategoryName = "Grocery" },
            new Category { Id = 20, StoreId = 2, CategoryName = "Other Shop Grocery" });
        await db.SaveChangesAsync();

        Assert.Equal(200, await db.ProductCatalogItems.CountAsync());
        Assert.All(
            await db.ProductCatalogItems.ToListAsync(),
            item => Assert.False(string.IsNullOrWhiteSpace(item.ImagePath)));

        return (admin.Id, customer.Id, otherStoreAdmin.Id);
    }

    private static User CreateUser(string email, int storeId)
    {
        return new User
        {
            Name = "Test User",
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

    private static string GetCatalogAssetsDirectory()
    {
        return Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "..",
            "wwwroot",
            "catalog"));
    }

    private static HttpRequestMessage CreateBulkRequest(
        int userId,
        int storeId,
        int categoryId = 10)
    {
        var content = new MultipartFormDataContent();
        AddProductFields(content, 0, "Test Product", "10", "1", categoryId.ToString());
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/product/bulk")
        {
            Content = content
        };
        AddUserHeaders(request, userId, storeId);
        return request;
    }

    private static void AddProductFields(
        MultipartFormDataContent content,
        int index,
        string name,
        string price,
        string quantity,
        string categoryId)
    {
        content.Add(new StringContent(name), $"Products[{index}].ProductName");
        content.Add(new StringContent(price), $"Products[{index}].Price");
        content.Add(new StringContent(quantity), $"Products[{index}].Quantity");
        content.Add(new StringContent(categoryId), $"Products[{index}].CategoryId");
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        int userId,
        int? storeId)
    {
        var request = new HttpRequestMessage(method, path);
        AddUserHeaders(request, userId, storeId);
        return client.SendAsync(request);
    }

    private static void AddUserHeaders(
        HttpRequestMessage request,
        int userId,
        int? storeId)
    {
        request.Headers.Add("X-Test-User-Id", userId.ToString());
        if (storeId is int selectedStoreId)
        {
            request.Headers.Add("X-Store-Id", selectedStoreId.ToString());
        }
    }

    private sealed class ProductCatalogTestAuthHandler
        : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public ProductCatalogTestAuthHandler(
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

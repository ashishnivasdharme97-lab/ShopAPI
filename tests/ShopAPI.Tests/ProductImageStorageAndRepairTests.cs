using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using ShopAPI.Data;
using ShopAPI.Middleware;
using ShopAPI.Models;
using ShopAPI.Services;

namespace ShopAPI.Tests;

public sealed class ProductImageStorageAndRepairTests
{
    [Fact]
    public async Task ConfiguredStorageCopiesLegacyFilesAndSavesUploadsToPersistentRoot()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            var webRoot = Path.Combine(root, "wwwroot");
            var legacyRoot = Path.Combine(webRoot, "images");
            var persistentRoot = Path.Combine(root, "persistent-images");
            Directory.CreateDirectory(legacyRoot);
            await File.WriteAllBytesAsync(
                Path.Combine(legacyRoot, "legacy.jpg"),
                [0xff, 0xd8, 0xff]);

            var storage = CreateStorage(webRoot, persistentRoot);

            Assert.True(File.Exists(Path.Combine(persistentRoot, "legacy.jpg")));

            var upload = new FormFile(
                new MemoryStream([0xff, 0xd8, 0xff]),
                0,
                3,
                "ProductImage",
                "new-product.jpg")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            };

            var storedImage = await storage.SaveAsync(upload);

            Assert.StartsWith("images/", storedImage.RelativePath);
            Assert.StartsWith(persistentRoot, storedImage.PhysicalPath);
            Assert.True(File.Exists(storedImage.PhysicalPath));
            Assert.True(storage.StoredImageExists(
                Path.GetFileName(storedImage.PhysicalPath)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ProductImageRepairMapsOnlyVerifiedCatalogPhotosAndIsIdempotent()
    {
        var root = CreateTemporaryDirectory();
        var webRoot = Path.Combine(root, "wwwroot");
        var catalogRoot = Path.Combine(webRoot, "catalog");
        Directory.CreateDirectory(catalogRoot);
        File.Copy(
            Path.Combine(GetCatalogAssetsDirectory(), "0001.jpg"),
            Path.Combine(catalogRoot, "0001.jpg"));

        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
            "Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        try
        {
            var environment = CreateEnvironment(webRoot);
            var imageStorage = new ProductImageStorage(
                environment,
                new ConfigurationBuilder().Build(),
                NullLogger<ProductImageStorage>.Instance);

            await using var db = new AppDbContext(
                options,
                new StoreContext { StoreId = 1 });
            await db.Database.EnsureCreatedAsync();
            db.Stores.Add(new Store
            {
                Id = 1,
                Name = "Test",
                Code = "TEST",
                StoreName = "Test",
                StoreCode = "TEST",
                Address = "Test"
            });
            await db.SaveChangesAsync();

            var category = new Category { CategoryName = "Grocery" };
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            var rice = new Product
            {
                ProductName = "Rice (तांदूळ)",
                Description = string.Empty,
                Price = 100,
                Quantity = 7,
                CategoryId = category.Id,
                ProductImage = "https://shopapi-5amg.onrender.com/catalog/0001.svg"
            };
            var riceWithBareImagePath = new Product
            {
                ProductName = "Rice (तांदूळ)",
                Description = string.Empty,
                Price = 90,
                Quantity = 3,
                CategoryId = category.Id,
                ProductImage = "/"
            };
            var chickpeas = new Product
            {
                ProductName = "Whole Chickpeas (काबुली चणे)",
                Description = string.Empty,
                Price = 55,
                Quantity = 4,
                CategoryId = category.Id,
                ProductImage = "https://shopapi-5amg.onrender.com/catalog/0016.svg"
            };
            var unavailableUpload = new Product
            {
                ProductName = "Special Grocery",
                Description = string.Empty,
                Price = 25,
                Quantity = 2,
                CategoryId = category.Id,
                ProductImage = "images/missing.jpg"
            };
            var laundrySoap = new Product
            {
                ProductName = "Laundry Soap (कपडे धुण्याचा साबण)",
                Description = string.Empty,
                Price = 20,
                Quantity = 2,
                CategoryId = category.Id,
                ProductImage = "/catalog/0086.svg"
            };
            var bathingSoap = new Product
            {
                ProductName = "Bathing Soap (अंघोळीचा साबण)",
                Description = string.Empty,
                Price = 15,
                Quantity = 5,
                CategoryId = category.Id,
                ProductImage = "/catalog/0089.svg"
            };
            db.Products.AddRange(
                rice,
                riceWithBareImagePath,
                chickpeas,
                unavailableUpload,
                laundrySoap,
                bathingSoap);
            await db.SaveChangesAsync();

            var service = new ProductImageRepairService(
                db,
                imageStorage,
                NullLogger<ProductImageRepairService>.Instance);

            var firstReport = await service.RepairAsync();

            Assert.Equal(6, firstReport.UpdatedProductCount);
            Assert.Equal(
                new[]
                {
                    chickpeas.Id,
                    unavailableUpload.Id,
                    laundrySoap.Id,
                    bathingSoap.Id
                },
                firstReport.ProductIdsWithoutPhoto.OrderBy(id => id));
            Assert.Equal("catalog/0001.jpg", rice.ProductImage);
            Assert.Equal("catalog/0001.jpg", riceWithBareImagePath.ProductImage);
            Assert.Equal(string.Empty, chickpeas.ProductImage);
            Assert.Equal(string.Empty, unavailableUpload.ProductImage);
            Assert.Equal(string.Empty, laundrySoap.ProductImage);
            Assert.Equal(string.Empty, bathingSoap.ProductImage);
            Assert.Equal(100m, rice.Price);
            Assert.Equal(7, rice.Quantity);
            Assert.Equal(category.Id, rice.CategoryId);

            var secondReport = await service.RepairAsync();

            Assert.Equal(0, secondReport.UpdatedProductCount);
            Assert.Equal(
                firstReport.ProductIdsWithoutPhoto,
                secondReport.ProductIdsWithoutPhoto);
        }
        finally
        {
            await connection.DisposeAsync();
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task PublicImageStaticFilesReturnJpegAndFlutterWebCorsHeaders()
    {
        var root = CreateTemporaryDirectory();
        try
        {
            await File.WriteAllBytesAsync(
                Path.Combine(root, "test.jpg"),
                [0xff, 0xd8, 0xff]);
            var catalogRoot = GetCatalogAssetsDirectory();
            var catalogPhoto = await File.ReadAllBytesAsync(
                Path.Combine(catalogRoot, "0001.jpg"));

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddConfiguredFlutterWebCors(
                builder.Configuration,
                builder.Environment);

            await using var app = builder.Build();
            app.UseRouting();
            app.UseWhen(
                context => context.Request.Path.StartsWithSegments("/images") ||
                           context.Request.Path.StartsWithSegments("/catalog"),
                branch => branch.UseCors(
                    FlutterWebCorsExtensions.PublicImageFilesPolicyName));
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(root),
                RequestPath = "/images"
            });
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(catalogRoot),
                RequestPath = "/catalog"
            });
            await app.StartAsync();

            using var client = app.GetTestClient();
            await AssertImageResponseAsync(
                client,
                "/images/test.jpg",
                [0xff, 0xd8, 0xff]);
            await AssertImageResponseAsync(
                client,
                "/catalog/0001.jpg",
                catalogPhoto);
            foreach (var catalogId in new[] { 86, 89 })
            {
                using var missingPhoto = await client.GetAsync(
                    $"/catalog/{catalogId:0000}.jpg");
                Assert.Equal(HttpStatusCode.NotFound, missingPhoto.StatusCode);

                using var illustration = await client.GetAsync(
                    $"/catalog/{catalogId:0000}.svg");
                Assert.Equal(HttpStatusCode.OK, illustration.StatusCode);
                Assert.Equal(
                    "image/svg+xml",
                    illustration.Content.Headers.ContentType?.MediaType);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task AssertImageResponseAsync(
        HttpClient client,
        string path,
        byte[] expectedContent)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Origin", "https://flutter.example");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "image/jpeg",
            response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            "*",
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal(
            expectedContent,
            await response.Content.ReadAsByteArrayAsync());
    }

    private static string GetCatalogAssetsDirectory() =>
        Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "..",
            "wwwroot",
            "catalog"));

    private static ProductImageStorage CreateStorage(
        string webRoot,
        string persistentRoot)
    {
        return new ProductImageStorage(
            CreateEnvironment(webRoot),
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ProductImages:StoragePath"] = persistentRoot
                })
                .Build(),
            NullLogger<ProductImageStorage>.Instance);
    }

    private static TestWebHostEnvironment CreateEnvironment(string webRoot)
    {
        Directory.CreateDirectory(webRoot);
        return new TestWebHostEnvironment
        {
            ContentRootPath = Path.GetDirectoryName(webRoot)!,
            WebRootPath = webRoot,
            ContentRootFileProvider = new NullFileProvider(),
            WebRootFileProvider = new PhysicalFileProvider(webRoot),
            EnvironmentName = Environments.Development,
            ApplicationName = typeof(ProductImageStorage).Assembly.GetName().Name!
        };
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "ShopAPI.ProductImages",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = string.Empty;
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

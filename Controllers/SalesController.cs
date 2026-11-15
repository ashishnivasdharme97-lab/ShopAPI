using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopAPI.Data;
using ShopAPI.Models;
using ShopAPI.DTOs.Sales;
using ShopAPI.Services;


namespace ShopAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SalesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly NotificationEventService _notificationEventService;
        private readonly ILogger<SalesController> _logger;

        public SalesController(
            AppDbContext context,
            NotificationEventService notificationEventService,
            ILogger<SalesController> logger)
        {
            _context = context;
            _notificationEventService = notificationEventService;
            _logger = logger;
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateSale(
            [FromBody] CreateSaleDto dto,
            CancellationToken cancellationToken)
        {
            dto.IdempotencyKey = dto.IdempotencyKey.Trim();

            if (string.IsNullOrWhiteSpace(dto.IdempotencyKey))
            {
                ModelState.AddModelError(nameof(dto.IdempotencyKey), "An idempotency key is required.");
            }

            if (dto.TotalAmount <= 0 ||
                dto.PaidAmount < 0 ||
                dto.UdhariAmount < 0 ||
                dto.PaidAmount > dto.TotalAmount ||
                dto.UdhariAmount != dto.TotalAmount - dto.PaidAmount)
            {
                ModelState.AddModelError(
                    nameof(dto.UdhariAmount),
                    "TotalAmount must be positive and equal PaidAmount plus UdhariAmount.");
            }

            if (string.IsNullOrWhiteSpace(dto.PaymentMode))
            {
                ModelState.AddModelError(nameof(dto.PaymentMode), "PaymentMode is required.");
            }

            if (dto.UdhariAmount > 0 && dto.DueDate is null)
            {
                ModelState.AddModelError(nameof(dto.DueDate), "DueDate is required when UdhariAmount is greater than zero.");
            }

            foreach (var item in dto.Items)
            {
                if (item.ProductId <= 0 || item.Quantity <= 0 || item.Rate < 0 || item.Amount < 0)
                {
                    ModelState.AddModelError(
                        nameof(dto.Items),
                        "Every item must have a valid product, positive quantity, and non-negative rate and amount.");
                    break;
                }
            }

            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var requestHash = ComputeRequestHash(dto);
            var existingSale = await FindSaleByIdempotencyKeyAsync(
                dto.IdempotencyKey,
                cancellationToken);

            if (existingSale is not null)
            {
                return ExistingSaleResult(existingSale, requestHash);
            }

            var registeredUserName = await _context.Users
                .Where(user => user.Id == dto.UserId)
                .Select(user => user.Name)
                .SingleOrDefaultAsync(cancellationToken);

            if (registeredUserName is null)
            {
                ModelState.AddModelError(nameof(dto.UserId), "The specified registered user does not exist.");
                return ValidationProblem(ModelState);
            }

            var customerName = string.IsNullOrWhiteSpace(dto.CustomerName)
                ? registeredUserName
                : dto.CustomerName.Trim();

            var productIds = dto.Items.Select(item => item.ProductId).Distinct().ToArray();
            var products = await _context.Products
                .Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, cancellationToken);

            var missingProductIds = productIds.Where(productId => !products.ContainsKey(productId)).ToArray();
            if (missingProductIds.Length > 0)
            {
                ModelState.AddModelError(
                    nameof(dto.Items),
                    $"Product IDs not found: {string.Join(", ", missingProductIds)}.");
                return ValidationProblem(ModelState);
            }

            try
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

                existingSale = await FindSaleByIdempotencyKeyAsync(
                    dto.IdempotencyKey,
                    cancellationToken);
                if (existingSale is not null)
                {
                    return ExistingSaleResult(existingSale, requestHash);
                }

                var now = DateTime.UtcNow;
                var sale = new Sale
                {
                    BillNo = "BILL-" + now.Ticks,
                    UserId = dto.UserId,
                    IdempotencyKey = dto.IdempotencyKey,
                    RequestHash = requestHash,
                    GrandTotal = dto.TotalAmount,
                    PaidAmount = dto.PaidAmount,
                    RemainingAmount = dto.UdhariAmount,
                    PaymentMode = dto.PaymentMode.Trim(),
                    CreatedAt = now,
                    CustomerName = customerName
                };

                foreach (var item in dto.Items)
                {
                    sale.SaleItems.Add(new SaleItem
                    {
                        ProductId = item.ProductId,
                        Rate = item.Rate,
                        Quantity = item.Quantity,
                        Amount = item.Amount
                    });

                    products[item.ProductId].Quantity -= item.Quantity;
                }

                _context.Sales.Add(sale);
                await _context.SaveChangesAsync(cancellationToken);

                var hasActiveDeviceToken = false;
                if (dto.UdhariAmount > 0)
                {
                    var dueDate = dto.DueDate!.Value;
                    _context.Udharis.Add(new Udhari
                    {
                        UserId = dto.UserId,
                        SaleId = sale.Id,
                        BillNo = sale.BillNo,
                        CustomerName = sale.CustomerName ?? string.Empty,
                        TotalAmount = sale.GrandTotal,
                        PaidAmount = sale.PaidAmount,
                        RemainingAmount = sale.RemainingAmount,
                        DueDate = dueDate,
                        CreatedAt = now
                    });

                    hasActiveDeviceToken = await _context.DeviceTokens.AnyAsync(
                        token => token.UserId == dto.UserId && token.IsActive,
                        cancellationToken);

                    await _notificationEventService.CreateAsync(
                        dto.UserId,
                        $"Bill {sale.BillNo} has an outstanding balance of {sale.RemainingAmount}.",
                        $"sale-udhari:{sale.Id}",
                        cancellationToken);
                }

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                var notificationStatus = dto.UdhariAmount == 0
                    ? "not required"
                    : hasActiveDeviceToken
                        ? "queued for this user's active device token"
                        : "not queued because the user has no active device token";

                _logger.LogInformation(
                    "Saved bill {BillNo} (sale {SaleId}) and Udhari amount {UdhariAmount} for user {UserId}; push notification status: {NotificationStatus}.",
                    sale.BillNo,
                    sale.Id,
                    sale.RemainingAmount,
                    sale.UserId,
                    notificationStatus);

                return CreatedAtAction(
                    nameof(GetSaleById),
                    new { id = sale.Id },
                    new
                    {
                        message = "Sale Added Successfully",
                        saleId = sale.Id,
                        billNo = sale.BillNo,
                        userId = sale.UserId,
                        totalAmount = sale.GrandTotal,
                        paidAmount = sale.PaidAmount,
                        remainingAmount = sale.RemainingAmount,
                        dueDate = dto.UdhariAmount > 0 ? dto.DueDate : null
                    });
            }
            catch (DbUpdateException exception) when (IsIdempotencyKeyViolation(exception))
            {
                _context.ChangeTracker.Clear();
                existingSale = await FindSaleByIdempotencyKeyAsync(
                    dto.IdempotencyKey,
                    cancellationToken);

                if (existingSale is null)
                {
                    throw;
                }

                _logger.LogInformation(
                    "Bill creation retry for idempotency key {IdempotencyKey} resolved to sale {SaleId}.",
                    dto.IdempotencyKey,
                    existingSale.Id);

                return ExistingSaleResult(existingSale, requestHash);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetSaleById(int id, CancellationToken cancellationToken)
        {
            var sale = await _context.Sales
                .AsNoTracking()
                .Include(item => item.SaleItems)
                .Include(item => item.Udhari)
                .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

            if (sale is null)
            {
                return NotFound(new { message = "Bill not found." });
            }

            return Ok(new
            {
                sale.Id,
                sale.BillNo,
                sale.UserId,
                sale.CustomerName,
                totalAmount = sale.GrandTotal,
                paidAmount = sale.PaidAmount,
                remainingAmount = sale.RemainingAmount,
                dueDate = sale.Udhari?.DueDate,
                sale.PaymentMode,
                sale.CreatedAt,
                items = sale.SaleItems.Select(item => new
                {
                    item.ProductId,
                    item.Rate,
                    item.Quantity,
                    item.Amount
                })
            });
        }

        private async Task<Sale?> FindSaleByIdempotencyKeyAsync(
            string idempotencyKey,
            CancellationToken cancellationToken)
        {
            return await _context.Sales
                .AsNoTracking()
                .Include(sale => sale.Udhari)
                .SingleOrDefaultAsync(
                    sale => sale.IdempotencyKey == idempotencyKey,
                    cancellationToken);
        }

        private IActionResult ExistingSaleResult(Sale sale, string requestHash)
        {
            if (!string.Equals(sale.RequestHash, requestHash, StringComparison.Ordinal))
            {
                return Conflict(new
                {
                    message = "This idempotencyKey has already been used with a different bill request."
                });
            }

            return Ok(new
            {
                message = "Sale already exists for this idempotencyKey.",
                saleId = sale.Id,
                billNo = sale.BillNo,
                userId = sale.UserId,
                totalAmount = sale.GrandTotal,
                paidAmount = sale.PaidAmount,
                remainingAmount = sale.RemainingAmount,
                dueDate = sale.Udhari?.DueDate
            });
        }

        private static string ComputeRequestHash(CreateSaleDto dto)
        {
            var requestJson = JsonSerializer.Serialize(dto);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(requestJson)));
        }

        private static bool IsIdempotencyKeyViolation(DbUpdateException exception)
        {
            return exception.GetBaseException() is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_Sales_IdempotencyKey"
            };
        }

[HttpGet("dashboard")]
public IActionResult Dashboard()
{
    var today = DateTime.UtcNow.Date;
    var now = DateTime.UtcNow;

    var totalUsers = _context.Users.Count();

    // Today
    var todaySales = _context.Sales
        .Where(x => x.CreatedAt.Date == today)
        .ToList();

    // Month
    var monthSales = _context.Sales
        .Where(x => x.CreatedAt.Month == now.Month &&
                    x.CreatedAt.Year == now.Year)
        .ToList();

    // Year
    var yearSales = _context.Sales
        .Where(x => x.CreatedAt.Year == now.Year)
        .ToList();

    // Overall
    var allSales = _context.Sales.ToList();

    return Ok(new
    {
        totalUsers,

        // Today
        todaySales = todaySales.Sum(x => x.GrandTotal),
        todayCollected = todaySales.Sum(x => x.PaidAmount),
        todayPending = todaySales.Sum(x => x.RemainingAmount),

        todayCash = todaySales
            .Where(x => x.PaymentMode == "Cash")
            .Sum(x => x.PaidAmount),

        todayUpi = todaySales
            .Where(x => x.PaymentMode == "UPI")
            .Sum(x => x.PaidAmount),

        // Month
        monthSales = monthSales.Sum(x => x.GrandTotal),
        monthCollected = monthSales.Sum(x => x.PaidAmount),
        monthPending = monthSales.Sum(x => x.RemainingAmount),

        // Year
        yearSales = yearSales.Sum(x => x.GrandTotal),
        yearCollected = yearSales.Sum(x => x.PaidAmount),
        yearPending = yearSales.Sum(x => x.RemainingAmount),

        // Overall
        totalSales = allSales.Sum(x => x.GrandTotal),
        totalCollected = allSales.Sum(x => x.PaidAmount),
        totalPending = allSales.Sum(x => x.RemainingAmount),

        totalBills = allSales.Count
    });
}

[HttpGet("master-report")]
public IActionResult GetMasterReport(string type = "daily")
{
    var now = DateTime.UtcNow;

    var sales = _context.Sales.AsQueryable();

    switch (type.ToLower())
    {
        case "daily":
            sales = sales.Where(x => x.CreatedAt.Date == now.Date);
            break;

        case "weekly":
            var startOfWeek = now.Date.AddDays(-(int)now.DayOfWeek);

            sales = sales.Where(x =>
                x.CreatedAt.Date >= startOfWeek &&
                x.CreatedAt.Date <= now.Date);
            break;

        case "monthly":
            sales = sales.Where(x =>
                x.CreatedAt.Month == now.Month &&
                x.CreatedAt.Year == now.Year);
            break;

        case "yearly":
            sales = sales.Where(x =>
                x.CreatedAt.Year == now.Year);
            break;

        case "overall":
            break;

        default:
            return BadRequest("Invalid report type.");
    }

    var summary = new SalesSummaryDto
    {
        TotalSales = sales.Sum(x => x.GrandTotal),

        CollectedAmount = sales.Sum(x => x.PaidAmount),

        PendingAmount = sales.Sum(x => x.RemainingAmount),

        CashCollection = sales
            .Where(x => x.PaymentMode == "Cash")
            .Sum(x => x.PaidAmount),

        UPICollection = sales
            .Where(x => x.PaymentMode == "UPI")
            .Sum(x => x.PaidAmount),

        TotalBills = sales.Count(),

        ProductsSold = sales
            .SelectMany(x => x.SaleItems)
            .Sum(i => i.Quantity)
    };

    return Ok(summary);
}
[HttpGet("payment-report")]
public IActionResult GetPaymentReport(string type = "daily")
{
    var now = DateTime.UtcNow;

    var sales = _context.Sales.AsQueryable();

    switch (type.ToLower())
    {
        case "daily":
            sales = sales.Where(x => x.CreatedAt.Date == now.Date);
            break;

        case "weekly":
            var startOfWeek = now.Date.AddDays(-(int)now.DayOfWeek);

            sales = sales.Where(x =>
                x.CreatedAt.Date >= startOfWeek &&
                x.CreatedAt.Date <= now.Date);
            break;

        case "monthly":
            sales = sales.Where(x =>
                x.CreatedAt.Month == now.Month &&
                x.CreatedAt.Year == now.Year);
            break;

        case "yearly":
            sales = sales.Where(x =>
                x.CreatedAt.Year == now.Year);
            break;

        case "overall":
            break;
    }

    var result = new PaymentReportDto
    {
        TotalSales = sales.Sum(x => x.GrandTotal),

        TotalCollection = sales.Sum(x => x.PaidAmount),

        PendingCollection = sales.Sum(x => x.RemainingAmount),

        CashCollection = sales
            .Where(x => x.PaymentMode == "Cash")
            .Sum(x => x.PaidAmount),

        UPICollection = sales
            .Where(x => x.PaymentMode == "UPI")
            .Sum(x => x.PaidAmount)
    };

    return Ok(result);
}
[HttpGet("product-report")]
public IActionResult GetProductReport(string type = "daily")
{
    var now = DateTime.UtcNow;

    var saleItems = _context.SaleItems.AsQueryable();

    switch (type.ToLower())
    {
        case "daily":
            saleItems = saleItems.Where(x =>
                x.Sale.CreatedAt.Date == now.Date);
            break;

        case "weekly":
            var startOfWeek = now.Date.AddDays(-(int)now.DayOfWeek);

            saleItems = saleItems.Where(x =>
                x.Sale.CreatedAt.Date >= startOfWeek &&
                x.Sale.CreatedAt.Date <= now.Date);
            break;

        case "monthly":
            saleItems = saleItems.Where(x =>
                x.Sale.CreatedAt.Month == now.Month &&
                x.Sale.CreatedAt.Year == now.Year);
            break;

        case "yearly":
            saleItems = saleItems.Where(x =>
                x.Sale.CreatedAt.Year == now.Year);
            break;

        case "overall":
            break;
    }

    var result = saleItems
        .GroupBy(x => new
        {
            x.ProductId,
            x.Product.ProductName,
            x.Product.Quantity
        })
        .Select(g => new ProductReportDto
        {
            ProductId = g.Key.ProductId,
            ProductName = g.Key.ProductName,
            TotalQuantitySold = g.Sum(x => x.Quantity),
            TotalSaleAmount = g.Sum(x => x.Amount),
            CurrentStock = g.Key.Quantity
        })
        .OrderByDescending(x => x.TotalQuantitySold)
        .ToList();

    return Ok(result);
}
[HttpGet("report")]
public IActionResult GetReport(string type = "daily")
{
    var now = DateTime.UtcNow;

    var sales = _context.Sales.AsQueryable();

    switch (type.ToLower())
    {
        case "daily":
            sales = sales.Where(x =>
                x.CreatedAt.Date == now.Date);
            break;

case "weekly":
{
    var startOfWeek = now.Date.AddDays(-(int)now.DayOfWeek);

    sales = sales.Where(x =>
        x.CreatedAt.Date >= startOfWeek &&
        x.CreatedAt.Date <= now.Date);

    break;
}
        case "monthly":
            sales = sales.Where(x =>
                x.CreatedAt.Month == now.Month &&
                x.CreatedAt.Year == now.Year);
            break;

        case "yearly":
            sales = sales.Where(x =>
                x.CreatedAt.Year == now.Year);
            break;

        case "overall":
            // Filter नाही
            break;
    }

    var result = sales
        .OrderByDescending(x => x.CreatedAt)
        .Select(x => new SaleReportDto
        {
            BillNo = x.BillNo,
            GrandTotal = x.GrandTotal,
            PaidAmount = x.PaidAmount,
            RemainingAmount = x.RemainingAmount,
            PaymentMode = x.PaymentMode,
            CreatedAt = x.CreatedAt
        })
        .ToList();

    return Ok(result);
}

[HttpGet("udhari-report")]
public IActionResult GetUdhariReport(string type = "daily")
{
    var now = DateTime.UtcNow;
    var sales = _context.Sales.AsQueryable();

    switch (type.ToLower())
    {
        case "daily":
            sales = sales.Where(x => x.CreatedAt.Date == now.Date);
            break;

        case "weekly":
            var startOfWeek = now.Date.AddDays(-(int)now.DayOfWeek);
            sales = sales.Where(x => x.CreatedAt.Date >= startOfWeek && x.CreatedAt.Date <= now.Date);
            break;

        case "monthly":
            sales = sales.Where(x => x.CreatedAt.Month == now.Month && x.CreatedAt.Year == now.Year);
            break;

        case "yearly":
            sales = sales.Where(x => x.CreatedAt.Year == now.Year);
            break;

        case "overall":
            break;

        default:
            return BadRequest(new { message = "Invalid report type. Use daily, weekly, monthly, yearly, or overall." });
    }

    var pendingSales = sales
        .Where(x => x.RemainingAmount > 0)
        .OrderByDescending(x => x.CreatedAt)
        .ToList();

    var groupedByCustomer = pendingSales
        .GroupBy(x => x.CustomerName ?? "Unknown")
        .Select(g => new
        {
            customerName = g.Key,
            totalPending = g.Sum(x => x.RemainingAmount),
            billCount = g.Count(),
            lastBillDate = g.Max(x => x.CreatedAt)
        })
        .OrderByDescending(x => x.totalPending)
        .ToList();

    return Ok(new
    {
        type = type.ToLower(),
        totalPending = pendingSales.Sum(x => x.RemainingAmount),
        customerCount = groupedByCustomer.Count,
        customers = groupedByCustomer
    });
}

[HttpGet]
public IActionResult GetAllSales()
{
    var sales = _context.Sales
    .Select(x => new
    {
        x.Id,
        x.BillNo,
        x.CustomerId,
        x.GrandTotal,
        x.PaidAmount,
        x.RemainingAmount,
        x.PaymentMode,
        x.CreatedAt,

        Items = x.SaleItems.Select(i => new
        {
            i.ProductId,
            i.Rate,
            i.Quantity,
            i.Amount
        })
    })
    .OrderByDescending(x => x.CreatedAt)
    .ToList();

return Ok(sales);
}
    }



}

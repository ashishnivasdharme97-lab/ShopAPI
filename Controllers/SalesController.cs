using System.Security.Cryptography;
using System.Text.Json;
﻿using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.Models;
using ShopAPI.DTOs.Sales;
using ShopAPI.Services;


namespace ShopAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class SalesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly NotificationEventService _notificationEvents;
        private readonly ILogger<SalesController>? _logger;

        public SalesController(
            AppDbContext context,
            NotificationEventService notificationEvents,
            ILogger<SalesController>? logger = null)
        {
            _context = context;
            _notificationEvents = notificationEvents;
            _logger = logger;
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> CreateSale(
            [FromBody] CreateSaleDto dto,
            CancellationToken cancellationToken)
        {
            if (_context.CurrentStoreId is not int storeId ||
                !int.TryParse(User.FindFirst("StoreId")?.Value, out var claimStoreId) ||
                claimStoreId != storeId)
            {
                return Forbid();
            }

            if (dto.TotalAmount < 0 ||
                dto.PaidAmount < 0 ||
                dto.UdhariAmount < 0 ||
                dto.TotalAmount != dto.PaidAmount + dto.UdhariAmount ||
                string.IsNullOrWhiteSpace(dto.PaymentMode) ||
                dto.Items is null ||
                dto.Items.Count == 0)
            {
                return SaleProblem(
                    StatusCodes.Status400BadRequest,
                    "invalid_sale",
                    "Invalid sale",
                    "Sale amounts, payment mode, and items must be valid.");
            }

            var idempotencyKey = string.IsNullOrWhiteSpace(dto.IdempotencyKey)
                ? null
                : dto.IdempotencyKey.Trim();
            var requestHash = idempotencyKey is null ? null : ComputeRequestHash(dto);

            if (idempotencyKey is not null)
            {
                var existingSale = await _context.Sales
                    .Include(sale => sale.SaleItems)
                    .FirstOrDefaultAsync(
                        sale => sale.IdempotencyKey == idempotencyKey,
                        cancellationToken);

                if (existingSale is not null)
                {
                    if (existingSale.RequestHash is not null &&
                        !string.Equals(existingSale.RequestHash, requestHash, StringComparison.Ordinal))
                    {
                        return Conflict(new
                        {
                            message = "The idempotency key was already used with a different sale request."
                        });
                    }

                    return await ExistingSaleResponseAsync(
                        existingSale,
                        cancellationToken);
                }
            }

            User? customer = null;
            string customerName;
            string? customerPhone = null;

            if (dto.UserId is > 0)
            {
                customer = await _context.Users
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        user => user.Id == dto.UserId && user.Role == "User",
                        cancellationToken);

                if (customer is null ||
                    !await IsCustomerInStoreAsync(customer, storeId, cancellationToken))
                {
                    _logger?.LogWarning(
                        "Sale rejected: customer was not found or is not accessible in store {StoreId}.",
                        storeId);
                    return ResourceNotFoundProblem(
                        "customer",
                        "customer_not_found",
                        $"Customer {dto.UserId} was not found or is not accessible in the selected store.");
                }

                customerName = customer.Name;
            }
            else
            {
                customerName = dto.CustomerName?.Trim() ?? string.Empty;
                customerPhone = CustomerPhoneNormalizer.Normalize(dto.CustomerPhone);
                if (customerName.Length is 0 or > 200 || customerPhone is null)
                {
                    return SaleProblem(
                        StatusCodes.Status400BadRequest,
                        "invalid_guest_customer",
                        "Invalid guest customer",
                        "For a guest customer, provide a name and a valid phone number.");
                }
            }

            if (dto.Items.Any(item =>
                    item.ProductId <= 0 ||
                    item.Quantity <= 0 ||
                    item.Rate < 0 ||
                    item.Amount < 0))
            {
                return SaleProblem(
                    StatusCodes.Status400BadRequest,
                    "invalid_sale_item",
                    "Invalid sale item",
                    "Sale items must contain valid products, quantities, and amounts.");
            }

            var productIds = dto.Items.Select(item => item.ProductId).Distinct().ToList();
            var products = await _context.Products
                .Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, cancellationToken);

            if (products.Count != productIds.Count)
            {
                var missingProductIds = productIds.Except(products.Keys).ToArray();
                _logger?.LogWarning(
                    "Sale rejected: one or more products were not found in store {StoreId}.",
                    storeId);
                return ResourceNotFoundProblem(
                    "product",
                    "product_not_found",
                    $"Product(s) {string.Join(", ", missingProductIds)} were not found in the selected store.");
            }

            foreach (var item in dto.Items)
            {
                if (products[item.ProductId].Quantity < item.Quantity)
                {
                    return SaleProblem(
                        StatusCodes.Status409Conflict,
                        "insufficient_stock",
                        "Insufficient stock",
                        $"Product {item.ProductId} does not have enough stock.");
                }
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            var sale = new Sale
            {
                BillNo = "BILL-" + DateTime.UtcNow.Ticks,
                UserId = customer?.Id,
                IdempotencyKey = idempotencyKey,
                RequestHash = requestHash,
                CustomerId = customer?.Id,
                CustomerName = customerName,
                CustomerPhone = customerPhone ?? customer?.PhoneNumber,
                GrandTotal = dto.TotalAmount,
                PaidAmount = dto.PaidAmount,
                RemainingAmount = dto.UdhariAmount,
                PaymentMode = dto.PaymentMode.Trim(),
                DueDate = dto.DueDate,
                CreatedAt = DateTime.UtcNow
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

            // Legacy store sales may omit a due date. Keep those balances in the
            // store's existing Sales ledger; only dated debts can be represented
            // in the user-facing Udhari contract.
            if (customer is not null && dto.UdhariAmount > 0 && dto.DueDate is not null)
            {
                _context.Udharis.Add(new Udhari
                {
                    UserId = customer.Id,
                    SaleId = sale.Id,
                    BillNo = sale.BillNo,
                    CustomerName = customerName,
                    TotalAmount = sale.GrandTotal,
                    PaidAmount = sale.PaidAmount,
                    RemainingAmount = sale.RemainingAmount,
                    DueDate = dto.DueDate!.Value,
                    CreatedAt = sale.CreatedAt
                });
                await _context.SaveChangesAsync(cancellationToken);
            }

            decimal outstandingUdhari = dto.UdhariAmount;
            if (customer is not null)
            {
                outstandingUdhari = await GetOutstandingUdhariAsync(
                    _context.Sales.Where(item =>
                        item.StoreId == storeId &&
                        item.CustomerId == customer.Id),
                    cancellationToken);

                await _notificationEvents.CreateAsync(
                    customer.Id,
                    $"D-smart मधील खरेदीबद्दल धन्यवाद, {customerName}! या खरेदीची उधारी ₹{dto.UdhariAmount:0.00}; एकूण बाकी उधारी ₹{outstandingUdhari:0.00}.",
                    $"sale:{sale.Id}:created",
                    cancellationToken);
            }
            else
            {
                outstandingUdhari = await GetOutstandingUdhariAsync(
                    _context.Sales
                    .Where(item =>
                        item.StoreId == storeId &&
                        item.CustomerId == null &&
                        item.CustomerPhone == customerPhone),
                    cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            return Ok(BuildSaleResponse(
                sale,
                products,
                outstandingUdhari,
                customer is null));
        }

        private async Task<IActionResult> ExistingSaleResponseAsync(
            Sale sale,
            CancellationToken cancellationToken)
        {
            var productIds = sale.SaleItems.Select(item => item.ProductId).Distinct().ToList();
            var products = await _context.Products
                .Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, cancellationToken);
            var storeId = _context.CurrentStoreId
                ?? throw new InvalidOperationException("A store must be selected for sales.");
            var saleBalances = sale.CustomerId is int customerId
                ? _context.Sales.Where(item =>
                    item.StoreId == storeId &&
                    item.CustomerId == customerId)
                : _context.Sales.Where(item =>
                    item.StoreId == storeId &&
                    item.CustomerId == null &&
                    item.CustomerPhone == sale.CustomerPhone);
            var outstandingUdhari = await GetOutstandingUdhariAsync(
                saleBalances,
                cancellationToken);

            return Ok(BuildSaleResponse(sale, products, outstandingUdhari, sale.CustomerId is null));
        }

        private static string ComputeRequestHash(CreateSaleDto dto)
        {
            var payload = JsonSerializer.SerializeToUtf8Bytes(dto);
            return Convert.ToHexString(SHA256.HashData(payload));
        }

        private static async Task<decimal> GetOutstandingUdhariAsync(
            IQueryable<Sale> sales,
            CancellationToken cancellationToken)
        {
            var balances = await sales
                .Where(sale => sale.RemainingAmount > 0)
                .Select(sale => sale.RemainingAmount)
                .ToListAsync(cancellationToken);
            return balances.Sum();
        }

        private async Task<bool> IsCustomerInStoreAsync(
            User customer,
            int storeId,
            CancellationToken cancellationToken)
        {
            return await _context.StoreMemberships
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(
                    item =>
                        item.UserId == customer.Id &&
                        item.StoreId == storeId &&
                        item.Role == StoreRole.Customer &&
                        item.Status == MembershipStatus.Active &&
                        item.Store.Status == StoreStatus.Approved,
                    cancellationToken);
        }

        private static object BuildSaleResponse(
            Sale sale,
            IReadOnlyDictionary<int, Product> products,
            decimal outstandingUdhari,
            bool isGuest)
        {
            var billItems = sale.SaleItems
                .Select(item => new
                {
                    item.Id,
                    item.ProductId,
                    productName = products.TryGetValue(item.ProductId, out var product)
                        ? product.ProductName
                        : null,
                    item.Rate,
                    item.Quantity,
                    item.Amount
                })
                .ToList();

            var bill = new
            {
                id = sale.Id,
                saleId = sale.Id,
                billNo = sale.BillNo,
                billNumber = sale.BillNo,
                userId = sale.CustomerId,
                customerId = sale.CustomerId,
                customerName = sale.CustomerName,
                customerPhone = sale.CustomerPhone,
                totalAmount = sale.GrandTotal,
                grandTotal = sale.GrandTotal,
                paidAmount = sale.PaidAmount,
                udhariAmount = sale.RemainingAmount,
                remainingAmount = sale.RemainingAmount,
                dueDate = sale.DueDate,
                paymentMode = sale.PaymentMode,
                createdAt = sale.CreatedAt,
                createdAtUtc = sale.CreatedAt,
                items = billItems
            };

            return new
            {
                message = "Sale Added Successfully",
                bill,
                id = sale.Id,
                saleId = sale.Id,
                billNo = sale.BillNo,
                billNumber = sale.BillNo,
                userId = sale.CustomerId,
                customerId = sale.CustomerId,
                customerName = sale.CustomerName,
                customerPhone = sale.CustomerPhone,
                totalAmount = sale.GrandTotal,
                grandTotal = sale.GrandTotal,
                paidAmount = sale.PaidAmount,
                udhariAmount = sale.RemainingAmount,
                remainingAmount = sale.RemainingAmount,
                dueDate = sale.DueDate,
                paymentMode = sale.PaymentMode,
                createdAt = sale.CreatedAt,
                createdAtUtc = sale.CreatedAt,
                items = billItems,
                outstandingUdhari,
                customerMessagePreview = isGuest
                    ? $"नमस्कार {sale.CustomerName}, D-smart मधील खरेदीबद्दल धन्यवाद! तुमची एकूण उधारी ₹{outstandingUdhari:0.00} आहे. D-smart app install करून तुमची उधारी पाहा."
                    : null,
                smsProviderConfigured = false,
                smsSent = false,
                phoneNotification = "SMS provider is not configured."
            };
        }

        private ObjectResult ResourceNotFoundProblem(
            string resource,
            string code,
            string detail)
        {
            var result = SaleProblem(
                StatusCodes.Status404NotFound,
                code,
                $"{char.ToUpperInvariant(resource[0])}{resource[1..]} not found",
                detail,
                resource);
            return result;
        }

        private ObjectResult SaleProblem(
            int statusCode,
            string code,
            string title,
            string detail,
            string? resource = null)
        {
            var problem = new ProblemDetails
            {
                Type = $"https://shopapi/problems/{code.Replace('_', '-')}",
                Title = title,
                Status = statusCode,
                Detail = detail,
                Instance = HttpContext.Request.Path
            };
            problem.Extensions["code"] = code;
            if (resource is not null)
            {
                problem.Extensions["resource"] = resource;
            }

            return new ObjectResult(problem)
            {
                StatusCode = statusCode,
                ContentTypes = { "application/problem+json" }
            };
        }

[HttpGet("dashboard")]
public IActionResult Dashboard()
{
    var today = DateTime.UtcNow.Date;
    var now = DateTime.UtcNow;

    if (_context.CurrentStoreId is not int storeId)
    {
        return Forbid();
    }

    var totalUsers = _context.StoreMemberships
        .IgnoreQueryFilters()
        .Count(membership =>
            membership.StoreId == storeId &&
            membership.Role == StoreRole.Customer &&
            membership.Status == MembershipStatus.Active &&
            membership.Store.Status == StoreStatus.Approved &&
            membership.User.Role == "User");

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


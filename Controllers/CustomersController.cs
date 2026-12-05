using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopAPI.Data;
using ShopAPI.Services;
using ShopAPI.DTOs;
using ShopAPI.Models;
using System.Text;
using Npgsql;

namespace ShopAPI.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize]
public sealed class CustomersController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly NotificationEventService _notificationEvents;
    private readonly StoreContext _storeContext;
    private readonly ILogger<CustomersController>? _logger;

    public CustomersController(
        AppDbContext context,
        NotificationEventService notificationEvents,
        StoreContext storeContext,
        ILogger<CustomersController>? logger = null)
    {
        _context = context;
        _notificationEvents = notificationEvents;
        _storeContext = storeContext;
        _logger = logger;
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateCustomerAccount(
        [FromBody] CreateCustomerAccountRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_storeContext.StoreId is not int storeId ||
            !int.TryParse(User.FindFirst("StoreId")?.Value, out var claimStoreId) ||
            claimStoreId != storeId)
        {
            return Forbid();
        }

        var name = request.Name.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var phoneNumber = CustomerPhoneNormalizer.Normalize(request.PhoneNumber);

        if (name.Length == 0 ||
            phoneNumber is null ||
            Encoding.UTF8.GetByteCount(request.Password) > 72)
        {
            return BadRequest(new
            {
                message = "Provide a valid name, phone number, and password of at most 72 UTF-8 bytes."
            });
        }

        var emailAlreadyRegistered = await _context.Users
            .IgnoreQueryFilters()
            .AnyAsync(user => user.Email.ToLower() == email, cancellationToken);

        if (emailAlreadyRegistered)
        {
            return Conflict(new { message = "An account with this email already exists." });
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        var customer = new User
        {
            Name = name,
            Email = email,
            Password = passwordHash,
            PasswordHash = passwordHash,
            PhoneNumber = phoneNumber,
            Mobile = phoneNumber,
            Role = "User"
        };

        _context.Users.Add(customer);
        await _context.SaveChangesAsync(cancellationToken);

        _context.StoreMemberships.Add(new StoreMembership
        {
            UserId = customer.Id,
            StoreId = storeId,
            Role = StoreRole.Customer,
            Status = MembershipStatus.Active,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Ok(new
        {
            customerId = customer.Id,
            customer.Name,
            customer.Email,
            customer.PhoneNumber,
            customer.Role
        });
    }

    [HttpGet]
    [HttpGet("registered-users")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetRegisteredUsers(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentStoreId(out var storeId))
        {
            return Forbid();
        }

        var users = await _context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(user =>
                user.Role == "User" &&
                _context.StoreMemberships
                    .IgnoreQueryFilters()
                    .Any(membership =>
                        membership.UserId == user.Id &&
                        membership.StoreId == storeId &&
                        membership.Role == StoreRole.Customer &&
                        membership.Status == MembershipStatus.Active &&
                        membership.Store.Status == StoreStatus.Approved))
            .OrderBy(user => user.Name)
            .Select(user => new
            {
                id = user.Id,
                userId = user.Id,
                name = user.Name,
                email = user.Email,
                phoneNumber = user.PhoneNumber ?? user.Mobile,
            })
            .ToListAsync(cancellationToken);

        var customerIds = users.Select(user => user.id).ToHashSet();
        var outstandingBalances = await _context.Sales
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(sale =>
                sale.StoreId == storeId &&
                sale.CustomerId != null &&
                sale.RemainingAmount > 0)
            .Select(sale => new { sale.CustomerId, sale.RemainingAmount })
            .ToListAsync(cancellationToken);
        var outstandingByCustomer = outstandingBalances
            .Where(sale => customerIds.Contains(sale.CustomerId!.Value))
            .GroupBy(sale => sale.CustomerId!.Value)
            .ToDictionary(group => group.Key, group => group.Sum(sale => sale.RemainingAmount));

        return Ok(users.Select(user => new
        {
            user.id,
            user.userId,
            user.name,
            user.email,
            user.phoneNumber,
            outstandingUdhari = outstandingByCustomer.GetValueOrDefault(user.id)
        }));
    }

    [HttpGet("credit")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetCreditOverview(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentStoreId(out var storeId))
        {
            return Forbid();
        }

        var customerMemberships = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(membership =>
                membership.StoreId == storeId &&
                membership.Role == StoreRole.Customer &&
                membership.Status == MembershipStatus.Active &&
                membership.Store.Status == StoreStatus.Approved &&
                membership.User.Role == "User")
            .Select(membership => new
            {
                customerId = membership.UserId,
                customerName = membership.User.Name,
                phoneNumber = membership.User.PhoneNumber ?? membership.User.Mobile
            })
            .OrderBy(customer => customer.customerName)
            .ToListAsync(cancellationToken);

        var shopSales = await _context.Sales
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(sale => sale.StoreId == storeId)
            .Select(sale => new
            {
                sale.CustomerId,
                sale.CustomerName,
                sale.CustomerPhone,
                sale.RemainingAmount
            })
            .ToListAsync(cancellationToken);
        var registeredCustomerIds = customerMemberships
            .Select(customer => customer.customerId)
            .ToHashSet();
        var registeredSales = shopSales
            .Where(sale => sale.CustomerId is int customerId &&
                           registeredCustomerIds.Contains(customerId))
            .GroupBy(sale => sale.CustomerId!.Value)
            .ToDictionary(group => group.Key, group => group.ToList());
        var registeredCustomers = customerMemberships
            .Select(customer =>
            {
                var sales = registeredSales.GetValueOrDefault(customer.customerId) ?? [];
                return new
                {
                    customer.customerId,
                    customer.customerName,
                    customer.phoneNumber,
                    outstandingUdhari = sales
                        .Where(sale => sale.RemainingAmount > 0)
                        .Sum(sale => sale.RemainingAmount),
                    saleCount = sales.Count,
                    isRegistered = true
                };
            })
            .ToList();
        var guestCustomers = shopSales
            .Where(sale =>
                sale.CustomerId is null &&
                !string.IsNullOrEmpty(sale.CustomerPhone))
            .GroupBy(sale => sale.CustomerPhone)
            .Select(group => new
            {
                customerId = (int?)null,
                customerName = group.Max(sale => sale.CustomerName),
                phoneNumber = group.Key,
                outstandingUdhari = group
                    .Where(sale => sale.RemainingAmount > 0)
                    .Sum(sale => sale.RemainingAmount),
                saleCount = group.Count(),
                isRegistered = false
            })
            .OrderBy(customer => customer.customerName)
            .ToList();

        return Ok(new
        {
            registeredCustomers,
            newCustomers = guestCustomers
        });
    }

    [HttpGet("{customerId:int}/credit")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCustomerCredit(
        int customerId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentStoreId(out var storeId))
        {
            return Forbid();
        }

        return await GetRegisteredCustomerCredit(customerId, storeId, cancellationToken);
    }

    [HttpPost("{customerId:int}/link-guest")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> LinkGuestCreditToRegisteredUser(
        int customerId,
        [FromBody] LinkGuestCustomerRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentStoreId(out var storeId))
        {
            return Forbid();
        }

        var normalizedPhone = CustomerPhoneNormalizer.Normalize(request.PhoneNumber);
        if (normalizedPhone is null)
        {
            return BadRequest(new { message = "A valid customer phone number is required." });
        }

        var customer = await _context.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                user => user.Id == customerId && user.Role == "User",
                cancellationToken);

        if (customer is null ||
            !await IsCustomerInStoreAsync(customer, storeId, cancellationToken))
        {
            return ResourceNotFoundProblem(
                "customer",
                "customer_not_found",
                "Registered customer was not found in the selected store.",
                storeId);
        }

        if (customer.PhoneNumber is not null &&
            CustomerPhoneNormalizer.Normalize(customer.PhoneNumber) != normalizedPhone)
        {
            return Conflict(new { message = "Phone number does not match the registered customer's phone." });
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        var guestSales = _context.Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL"
            ? await _context.Sales
                .FromSqlInterpolated(
                    $"SELECT * FROM \"Sales\" WHERE \"StoreId\" = {storeId} AND \"CustomerId\" IS NULL AND \"CustomerPhone\" = {normalizedPhone} FOR UPDATE")
                .ToListAsync(cancellationToken)
            : await _context.Sales
                .Where(sale =>
                    sale.StoreId == storeId &&
                    sale.CustomerId == null &&
                    sale.CustomerPhone == normalizedPhone)
                .ToListAsync(cancellationToken);

        if (guestSales.Count == 0)
        {
            return ResourceNotFoundProblem(
                "guest_credit",
                "guest_credit_not_found",
                "No unlinked guest credit was found for this phone number in the selected store.",
                storeId);
        }

        foreach (var sale in guestSales)
        {
            sale.CustomerId = customer.Id;
        }

        customer.PhoneNumber = normalizedPhone;
        await _context.SaveChangesAsync(cancellationToken);

        var outstandingBalances = await _context.Sales
            .Where(sale =>
                sale.StoreId == storeId &&
                sale.CustomerId == customer.Id &&
                sale.RemainingAmount > 0)
            .Select(sale => sale.RemainingAmount)
            .ToListAsync(cancellationToken);
        var outstandingUdhari = outstandingBalances.Sum();

        await _notificationEvents.CreateAsync(
            customer.Id,
            $"D-smart खाते जोडले आहे. तुमची एकूण बाकी उधारी ₹{outstandingUdhari:0.00} आहे.",
            $"guest-credit-linked:{customer.Id}:{normalizedPhone}",
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Ok(new
        {
            message = "Guest customer credit was linked to the registered account.",
            customerId = customer.Id,
            customerName = customer.Name,
            phoneNumber = normalizedPhone,
            linkedSales = guestSales.Count,
            outstandingUdhari
        });
    }

    [HttpGet("me/credit")]
    [Authorize(Roles = "User")]
    [ProducesResponseType<CustomerCreditResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMyCredit(CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
        {
            return Unauthorized(new { message = "A valid user ID is required." });
        }

        if (!TryGetCurrentStoreId(out var storeId))
        {
            return Forbid();
        }

        var customer = await _context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                user => user.Id == userId && user.Role == "User",
                cancellationToken);

        if (customer is null)
        {
            return Unauthorized(new { message = "The authenticated customer account was not found." });
        }

        if (!await IsCustomerInStoreAsync(customer, storeId, cancellationToken))
        {
            return Forbid();
        }

        return await GetRegisteredCustomerCredit(customer, storeId, cancellationToken);
    }

    [HttpGet("me/profile")]
    [ProducesResponseType<CustomerProfileResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerProfileResponseDto>> GetMyProfile(
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
        {
            return Unauthorized();
        }

        var customer = await _context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new CustomerProfileResponseDto(
                user.Id,
                user.Name,
                user.Email,
                user.PhoneNumber ?? user.Mobile))
            .FirstOrDefaultAsync(cancellationToken);

        return customer is null
            ? NotFound(new { message = "Customer profile was not found." })
            : Ok(customer);
    }

    [HttpGet("{customerId:int}/profile")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType<CustomerProfileResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerProfileResponseDto>> GetCustomerProfile(
        int customerId,
        CancellationToken cancellationToken)
    {
        var storeId = _storeContext.StoreId;
        if (storeId is null ||
            !int.TryParse(User.FindFirst("StoreId")?.Value, out var claimStoreId) ||
            claimStoreId != storeId)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Select a valid shop before requesting a customer profile."
            });
        }

        var belongsToShop = await _context.StoreMemberships
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                membership =>
                    membership.StoreId == storeId &&
                    membership.UserId == customerId &&
                    membership.Role == StoreRole.Customer &&
                    membership.Status == MembershipStatus.Active &&
                    membership.Store.Status == StoreStatus.Approved,
                cancellationToken);
        if (!belongsToShop)
        {
            return NotFound(new
            {
                message = "Customer was not found in the selected shop."
            });
        }

        var customer = await _context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(user => user.Id == customerId && user.Role == "User")
            .Select(user => new CustomerProfileResponseDto(
                user.Id,
                user.Name,
                user.Email,
                user.PhoneNumber ?? user.Mobile))
            .FirstOrDefaultAsync(cancellationToken);

        return customer is null
            ? NotFound(new { message = "Customer profile was not found." })
            : Ok(customer);
    }

    [HttpPut("me/profile")]
    [ProducesResponseType<CustomerProfileResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CustomerProfileResponseDto>> UpdateMyProfile(
        [FromBody] UpdateCustomerProfileRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId))
        {
            return Unauthorized();
        }

        var name = request.Name.Trim();
        var email = request.Email.Trim().ToLowerInvariant();
        var phoneNumber = CustomerPhoneNormalizer.Normalize(request.PhoneNumber);

        if (name.Length == 0 ||
            (!string.IsNullOrWhiteSpace(request.PhoneNumber) && phoneNumber is null))
        {
            return BadRequest(new
            {
                message = "Provide a valid name and phone number."
            });
        }

        var customer = await _context.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                user => user.Id == userId,
                cancellationToken);

        if (customer is null)
        {
            return NotFound(new { message = "Customer profile was not found." });
        }

        var emailAlreadyUsed = await _context.Users
            .IgnoreQueryFilters()
            .AnyAsync(
                user => user.Id != userId && user.Email.ToLower() == email,
                cancellationToken);

        if (emailAlreadyUsed)
        {
            return Conflict(new { message = "An account with this email already exists." });
        }

        customer.Name = name;
        customer.Email = email;
        customer.PhoneNumber = phoneNumber;
        customer.Mobile = phoneNumber;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_Users_Email"
            })
        {
            return Conflict(new { message = "An account with this email already exists." });
        }

        return Ok(new CustomerProfileResponseDto(
            customer.Id,
            customer.Name,
            customer.Email,
            customer.PhoneNumber));
    }

    [HttpGet("guest/credit")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGuestCredit(
        [FromQuery] string phoneNumber,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentStoreId(out var storeId))
        {
            return Forbid();
        }

        var normalizedPhone = CustomerPhoneNormalizer.Normalize(phoneNumber);
        if (normalizedPhone is null)
        {
            return BadRequest(new { message = "A valid customer phone number is required." });
        }

        var sales = await _context.Sales
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(sale =>
                sale.StoreId == storeId &&
                sale.CustomerId == null &&
                sale.CustomerPhone == normalizedPhone)
            .OrderByDescending(sale => sale.CreatedAt)
            .Select(sale => new
            {
                sale.Id,
                sale.BillNo,
                billNumber = sale.BillNo,
                sale.CustomerName,
                sale.CustomerPhone,
                totalAmount = sale.GrandTotal,
                grandTotal = sale.GrandTotal,
                sale.PaidAmount,
                udhariAmount = sale.RemainingAmount,
                remainingAmount = sale.RemainingAmount,
                sale.DueDate,
                sale.PaymentMode,
                createdAt = sale.CreatedAt,
                createdAtUtc = sale.CreatedAt,
                items = sale.SaleItems
                    .Where(item => item.StoreId == storeId)
                    .Select(item => new
                {
                    item.ProductId,
                    item.Rate,
                    item.Quantity,
                    item.Amount
                })
            })
            .ToListAsync(cancellationToken);

        if (sales.Count == 0)
        {
            return ResourceNotFoundProblem(
                "guest_credit",
                "guest_credit_not_found",
                "Guest credit history was not found in the selected store.",
                storeId);
        }

        return Ok(new
        {
            customerId = (int?)null,
            customerName = sales[0].CustomerName,
            phoneNumber = normalizedPhone,
            isRegistered = false,
            outstandingUdhari = sales.Sum(sale => sale.remainingAmount),
            sales
        });
    }

    private async Task<IActionResult> GetRegisteredCustomerCredit(
        int customerId,
        int storeId,
        CancellationToken cancellationToken)
    {
        var customer = await _context.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(user => user.Id == customerId && user.Role == "User")
            .FirstOrDefaultAsync(cancellationToken);

        if (customer is null ||
            !await IsCustomerInStoreAsync(customer, storeId, cancellationToken))
        {
            return ResourceNotFoundProblem(
                "customer",
                "customer_not_found",
                "Registered customer was not found in the selected store.",
                storeId);
        }

        return await GetRegisteredCustomerCredit(customer, storeId, cancellationToken);
    }

    private async Task<IActionResult> GetRegisteredCustomerCredit(
        User customer,
        int storeId,
        CancellationToken cancellationToken)
    {
        var sales = await _context.Sales
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(sale =>
                sale.StoreId == storeId &&
                sale.CustomerId == customer.Id)
            .OrderByDescending(sale => sale.CreatedAt)
            .Select(sale => new
            {
                sale.Id,
                sale.BillNo,
                billNumber = sale.BillNo,
                totalAmount = sale.GrandTotal,
                grandTotal = sale.GrandTotal,
                sale.PaidAmount,
                udhariAmount = sale.RemainingAmount,
                remainingAmount = sale.RemainingAmount,
                sale.DueDate,
                sale.PaymentMode,
                createdAt = sale.CreatedAt,
                createdAtUtc = sale.CreatedAt,
                items = sale.SaleItems
                    .Where(item => item.StoreId == storeId)
                    .Select(item => new
                {
                    item.ProductId,
                    item.Rate,
                    item.Quantity,
                    item.Amount
                })
            })
            .ToListAsync(cancellationToken);

        var customerPhone = customer.PhoneNumber ?? customer.Mobile;
        var store = await _context.Stores
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(item => item.Id == storeId)
            .Select(item => new { item.StoreName, item.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (store is null)
        {
            return Forbid();
        }

        var responseSales = sales
            .Select(sale =>
            {
                var createdAt = new DateTimeOffset(
                    DateTime.SpecifyKind(sale.createdAt, DateTimeKind.Utc));
                return new CustomerCreditSaleResponseDto(
                    sale.Id,
                    sale.BillNo,
                    sale.billNumber,
                    sale.totalAmount,
                    sale.grandTotal,
                    sale.PaidAmount,
                    sale.udhariAmount,
                    sale.remainingAmount,
                    sale.DueDate,
                    sale.PaymentMode,
                    createdAt,
                    createdAt,
                    sale.items
                        .Select(item => new CustomerCreditSaleItemResponseDto(
                            item.ProductId,
                            item.Rate,
                            item.Quantity,
                            item.Amount))
                        .ToList());
            })
            .ToList();

        return Ok(new CustomerCreditResponseDto(
            customer.Id,
            customer.Name,
            string.IsNullOrWhiteSpace(store.StoreName) ? store.Name : store.StoreName,
            customerPhone,
            responseSales
                .Where(sale => sale.RemainingAmount > 0)
                .Sum(sale => sale.RemainingAmount),
            true,
            new CustomerCreditProfileResponseDto(
                customer.Id,
                customer.Name,
                customer.Email,
                customerPhone),
            responseSales));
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

    private bool TryGetCurrentStoreId(out int storeId)
    {
        storeId = 0;
        if (_storeContext.StoreId is not int currentStoreId ||
            !int.TryParse(User.FindFirst("StoreId")?.Value, out var claimStoreId) ||
            claimStoreId != currentStoreId)
        {
            return false;
        }

        storeId = currentStoreId;
        return true;
    }

    private ObjectResult ResourceNotFoundProblem(
        string resource,
        string code,
        string detail,
        int storeId)
    {
        _logger?.LogWarning(
            "Customer API resource {Resource} was not found in store {StoreId} ({Code}).",
            resource,
            storeId,
            code);

        var problem = new ProblemDetails
        {
            Type = $"https://shopapi/problems/{code.Replace('_', '-')}",
            Title = $"{resource.Replace('_', ' ')} not found",
            Status = StatusCodes.Status404NotFound,
            Detail = detail,
            Instance = HttpContext.Request.Path
        };
        problem.Extensions["code"] = code;
        problem.Extensions["resource"] = resource;

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status404NotFound,
            ContentTypes = { "application/problem+json" }
        };
    }

    private bool TryGetAuthenticatedUserId(out int userId)
    {
        var claim =
            User.FindFirst(ClaimTypes.NameIdentifier) ??
            User.FindFirst("UserId") ??
            User.FindFirst("sub");

        return int.TryParse(claim?.Value, out userId) && userId > 0;
    }

}

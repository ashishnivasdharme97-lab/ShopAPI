using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ShopAPI.Data;
using ShopAPI.DTOs;

namespace ShopAPI.Services;

public sealed class RegisteredDataCleanupService
{
    private readonly AppDbContext _context;

    public RegisteredDataCleanupService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<RegisteredDataCleanupResponseDto> DeleteAllAsync(
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        await _context.Database.ExecuteSqlRawAsync(
            """
            CREATE TEMP TABLE "CleanupUserIds" ON COMMIT DROP AS
            SELECT "Id"
            FROM "Users"
            WHERE "Role" = 'User' OR "StoreId" IS NOT NULL
            UNION
            SELECT "UserId" FROM "StoreMemberships"
            UNION
            SELECT "UserId" FROM "StoreJoinRequests"
            UNION
            SELECT "CustomerId" FROM "Sales" WHERE "CustomerId" IS NOT NULL
            UNION
            SELECT "OwnerUserId" FROM "Stores" WHERE "OwnerUserId" IS NOT NULL
            """,
            cancellationToken);

        var counts = await ReadCountsAsync(
            transaction,
            cancellationToken);

        await _context.Database.ExecuteSqlRawAsync(
            """UPDATE "Stores" SET "OwnerUserId" = NULL WHERE "OwnerUserId" IS NOT NULL""",
            cancellationToken);
        await _context.Database.ExecuteSqlRawAsync(
            """DELETE FROM "Udharis" """,
            cancellationToken);
        await _context.Database.ExecuteSqlRawAsync(
            """DELETE FROM "Sales" """,
            cancellationToken);
        await _context.Database.ExecuteSqlRawAsync(
            """DELETE FROM "Stores" """,
            cancellationToken);
        await _context.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM "Users"
            WHERE "Id" IN (SELECT "Id" FROM pg_temp."CleanupUserIds")
            """,
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return counts;
    }

    private async Task<RegisteredDataCleanupResponseDto> ReadCountsAsync(
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        var connection = _context.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText =
            """
            SELECT
                (SELECT COUNT(*) FROM "Stores"),
                (SELECT COUNT(*) FROM pg_temp."CleanupUserIds"),
                (SELECT COUNT(*) FROM "Categories"),
                (SELECT COUNT(*) FROM "Products"),
                (SELECT COUNT(*) FROM "ProductRequests"),
                (SELECT COUNT(*) FROM "Pendings"),
                (SELECT COUNT(*) FROM "FestivalSchedules"),
                (SELECT COUNT(*) FROM "Sales"),
                (SELECT COUNT(*) FROM "Udharis"),
                (SELECT COUNT(*) FROM "SaleItems"),
                (SELECT COUNT(*) FROM "Notifications"),
                (SELECT COUNT(*) FROM "NotificationOutboxMessages"),
                (SELECT COUNT(*) FROM "DeviceTokens"
                    WHERE "UserId" IN (SELECT "Id" FROM pg_temp."CleanupUserIds")),
                (SELECT COUNT(*) FROM "StoreMemberships"),
                (SELECT COUNT(*) FROM "StoreJoinRequests")
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Could not read cleanup counts.");
        }

        return new RegisteredDataCleanupResponseDto(
            reader.GetInt64(0),
            reader.GetInt64(1),
            reader.GetInt64(2),
            reader.GetInt64(3),
            reader.GetInt64(4),
            reader.GetInt64(5),
            reader.GetInt64(6),
            reader.GetInt64(7),
            reader.GetInt64(8),
            reader.GetInt64(9),
            reader.GetInt64(10),
            reader.GetInt64(11),
            reader.GetInt64(12),
            reader.GetInt64(13),
            reader.GetInt64(14));
    }
}

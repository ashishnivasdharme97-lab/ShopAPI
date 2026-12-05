using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using ShopAPI.Data;

#nullable disable

namespace ShopAPI.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261205073810_AddAdminAuditLogs")]
public sealed class AddAdminAuditLogs : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AdminAuditLogs",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                ActorUserId = table.Column<int>(type: "integer", nullable: false),
                Action = table.Column<string>(type: "text", nullable: false),
                TargetType = table.Column<string>(type: "text", nullable: false),
                TargetId = table.Column<int>(type: "integer", nullable: false),
                Reason = table.Column<string>(type: "text", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_AdminAuditLogs", x => x.Id));

        migrationBuilder.CreateIndex(
            name: "IX_AdminAuditLogs_ActorUserId",
            table: "AdminAuditLogs",
            column: "ActorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_AdminAuditLogs_CreatedAtUtc",
            table: "AdminAuditLogs",
            column: "CreatedAtUtc");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AdminAuditLogs");
    }
}

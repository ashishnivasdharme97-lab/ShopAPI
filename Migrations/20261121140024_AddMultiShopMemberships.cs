using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ShopAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiShopMemberships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Users",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP");

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Mobile",
                table: "Users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PasswordHash",
                table: "Users",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Stores",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "AllowShopCodeJoining",
                table: "Stores",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "MobileNumber",
                table: "Stores",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OwnerUserId",
                table: "Stores",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Stores",
                type: "text",
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<string>(
                name: "StoreCode",
                table: "Stores",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "StoreName",
                table: "Stores",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                """
                UPDATE "Users"
                SET "PasswordHash" = "Password",
                    "IsActive" = TRUE,
                    "Mobile" = "PhoneNumber",
                    "CreatedAt" = COALESCE("CreatedAt", CURRENT_TIMESTAMP);

                UPDATE "Stores"
                SET "StoreName" = "Name",
                    "StoreCode" = "Code",
                    "Status" = 'Approved',
                    "AllowShopCodeJoining" = TRUE,
                    "Address" = COALESCE("Address", ''),
                    "OwnerUserId" = (
                        SELECT u."Id"
                        FROM "Users" u
                        WHERE u."StoreId" = "Stores"."Id"
                          AND u."Role" = 'Admin'
                        ORDER BY u."Id"
                        LIMIT 1
                    );
                """);

            migrationBuilder.CreateTable(
                name: "StoreJoinRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    StoreId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreJoinRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StoreJoinRequests_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StoreJoinRequests_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StoreMemberships",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    StoreId = table.Column<int>(type: "integer", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreMemberships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StoreMemberships_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StoreMemberships_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO "StoreMemberships"
                ("UserId", "StoreId", "Role", "Status", "CreatedAt")
                SELECT
                u."Id",
                u."StoreId",
                CASE
                    WHEN s."OwnerUserId" = u."Id" THEN 'ShopOwner'
                    WHEN u."Role" = 'Admin' THEN 'Admin'
                    ELSE 'Customer'
                END,
                'Active',
                CURRENT_TIMESTAMP
                FROM "Users" u
                JOIN "Stores" s ON s."Id" = u."StoreId"
                WHERE u."StoreId" > 0
                  AND NOT EXISTS (
                      SELECT 1
                      FROM "StoreMemberships" existing
                      WHERE existing."UserId" = u."Id"
                        AND existing."StoreId" = u."StoreId"
                  );
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stores_OwnerUserId",
                table: "Stores",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Stores_StoreCode",
                table: "Stores",
                column: "StoreCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StoreJoinRequests_StoreId",
                table: "StoreJoinRequests",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_StoreJoinRequests_UserId_StoreId",
                table: "StoreJoinRequests",
                columns: new[] { "UserId", "StoreId" },
                unique: true,
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_StoreMemberships_StoreId",
                table: "StoreMemberships",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_StoreMemberships_UserId_StoreId",
                table: "StoreMemberships",
                columns: new[] { "UserId", "StoreId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Stores_Users_OwnerUserId",
                table: "Stores",
                column: "OwnerUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Stores_Users_OwnerUserId",
                table: "Stores");

            migrationBuilder.DropTable(
                name: "StoreJoinRequests");

            migrationBuilder.DropTable(
                name: "StoreMemberships");

            migrationBuilder.DropIndex(
                name: "IX_Users_Email",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Stores_OwnerUserId",
                table: "Stores");

            migrationBuilder.DropIndex(
                name: "IX_Stores_StoreCode",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Mobile",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PasswordHash",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "AllowShopCodeJoining",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "MobileNumber",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "StoreCode",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "StoreName",
                table: "Stores");
        }
    }
}

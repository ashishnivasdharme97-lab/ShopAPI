using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ShopAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreTenantIsolation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductRequests_IdempotencyKey",
                table: "ProductRequests");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_EventKey",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_FestivalSchedules_Name_FestivalDate",
                table: "FestivalSchedules");

            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                table: "Users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "Sales",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "SaleItems",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "Products",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "ProductRequests",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "Pendings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "Notifications",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "FestivalSchedules",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "StoreId",
                table: "Categories",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Stores",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stores", x => x.Id);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO "Stores" ("Id", "Name", "Code", "CreatedAtUtc")
                VALUES (1, 'D-smart', 'DS-MAIN', CURRENT_TIMESTAMP);

                SELECT setval(
                    pg_get_serial_sequence('"Stores"', 'Id'),
                    (SELECT MAX("Id") FROM "Stores"),
                    true);

                UPDATE "Users" SET "StoreId" = 1 WHERE "StoreId" = 0;
                UPDATE "Categories" SET "StoreId" = 1 WHERE "StoreId" = 0;
                UPDATE "Products" SET "StoreId" = 1 WHERE "StoreId" = 0;
                UPDATE "Sales" SET "StoreId" = 1 WHERE "StoreId" = 0;
                UPDATE "SaleItems" SET "StoreId" = 1 WHERE "StoreId" = 0;
                UPDATE "ProductRequests" SET "StoreId" = 1 WHERE "StoreId" = 0;
                UPDATE "Pendings" SET "StoreId" = 1 WHERE "StoreId" = 0;
                UPDATE "FestivalSchedules" SET "StoreId" = 1 WHERE "StoreId" = 0;
                UPDATE "Notifications" SET "StoreId" = 1 WHERE "StoreId" = 0;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Users_StoreId",
                table: "Users",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Sales_StoreId",
                table: "Sales",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleItems_StoreId",
                table: "SaleItems",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_StoreId",
                table: "Products",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductRequests_StoreId",
                table: "ProductRequests",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductRequests_StoreId_IdempotencyKey",
                table: "ProductRequests",
                columns: new[] { "StoreId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Pendings_StoreId",
                table: "Pendings",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_StoreId",
                table: "Notifications",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_StoreId_EventKey",
                table: "Notifications",
                columns: new[] { "StoreId", "EventKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FestivalSchedules_StoreId",
                table: "FestivalSchedules",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_FestivalSchedules_StoreId_Name_FestivalDate",
                table: "FestivalSchedules",
                columns: new[] { "StoreId", "Name", "FestivalDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Categories_StoreId",
                table: "Categories",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Stores_Code",
                table: "Stores",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Stores_StoreId",
                table: "Categories",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_FestivalSchedules_Stores_StoreId",
                table: "FestivalSchedules",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_Stores_StoreId",
                table: "Notifications",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Pendings_Stores_StoreId",
                table: "Pendings",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductRequests_Stores_StoreId",
                table: "ProductRequests",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Stores_StoreId",
                table: "Products",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_SaleItems_Stores_StoreId",
                table: "SaleItems",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Sales_Stores_StoreId",
                table: "Sales",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Stores_StoreId",
                table: "Users",
                column: "StoreId",
                principalTable: "Stores",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Categories_Stores_StoreId",
                table: "Categories");

            migrationBuilder.DropForeignKey(
                name: "FK_FestivalSchedules_Stores_StoreId",
                table: "FestivalSchedules");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_Stores_StoreId",
                table: "Notifications");

            migrationBuilder.DropForeignKey(
                name: "FK_Pendings_Stores_StoreId",
                table: "Pendings");

            migrationBuilder.DropForeignKey(
                name: "FK_ProductRequests_Stores_StoreId",
                table: "ProductRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Stores_StoreId",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_SaleItems_Stores_StoreId",
                table: "SaleItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Sales_Stores_StoreId",
                table: "Sales");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Stores_StoreId",
                table: "Users");

            migrationBuilder.DropTable(
                name: "Stores");

            migrationBuilder.DropIndex(
                name: "IX_Users_StoreId",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Sales_StoreId",
                table: "Sales");

            migrationBuilder.DropIndex(
                name: "IX_SaleItems_StoreId",
                table: "SaleItems");

            migrationBuilder.DropIndex(
                name: "IX_Products_StoreId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ProductRequests_StoreId",
                table: "ProductRequests");

            migrationBuilder.DropIndex(
                name: "IX_ProductRequests_StoreId_IdempotencyKey",
                table: "ProductRequests");

            migrationBuilder.DropIndex(
                name: "IX_Pendings_StoreId",
                table: "Pendings");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_StoreId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_StoreId_EventKey",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_FestivalSchedules_StoreId",
                table: "FestivalSchedules");

            migrationBuilder.DropIndex(
                name: "IX_FestivalSchedules_StoreId_Name_FestivalDate",
                table: "FestivalSchedules");

            migrationBuilder.DropIndex(
                name: "IX_Categories_StoreId",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "PhoneNumber",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "Sales");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "SaleItems");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "ProductRequests");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "Pendings");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "FestivalSchedules");

            migrationBuilder.DropColumn(
                name: "StoreId",
                table: "Categories");

            migrationBuilder.CreateIndex(
                name: "IX_ProductRequests_IdempotencyKey",
                table: "ProductRequests",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EventKey",
                table: "Notifications",
                column: "EventKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FestivalSchedules_Name_FestivalDate",
                table: "FestivalSchedules",
                columns: new[] { "Name", "FestivalDate" },
                unique: true);
        }
    }
}

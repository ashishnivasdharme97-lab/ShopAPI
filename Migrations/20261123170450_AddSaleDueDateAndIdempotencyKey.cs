using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddSaleDueDateAndIdempotencyKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP INDEX IF EXISTS "IX_Sales_StoreId";

                ALTER TABLE "Sales"
                    ADD COLUMN IF NOT EXISTS "DueDate" date;

                ALTER TABLE "Sales"
                    ADD COLUMN IF NOT EXISTS "IdempotencyKey" text;

                CREATE UNIQUE INDEX IF NOT EXISTS "IX_Sales_StoreId_IdempotencyKey"
                    ON "Sales" ("StoreId", "IdempotencyKey")
                    WHERE "IdempotencyKey" IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP INDEX IF EXISTS "IX_Sales_StoreId_IdempotencyKey";

                ALTER TABLE "Sales"
                    DROP COLUMN IF EXISTS "DueDate";

                CREATE INDEX IF NOT EXISTS "IX_Sales_StoreId"
                    ON "Sales" ("StoreId");
                """);
        }
    }
}

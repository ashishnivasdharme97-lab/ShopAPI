using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddStoreRegistrationIdempotencyKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RegistrationIdempotencyKey",
                table: "Stores",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stores_RegistrationIdempotencyKey",
                table: "Stores",
                column: "RegistrationIdempotencyKey",
                unique: true,
                filter: "\"RegistrationIdempotencyKey\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Stores_RegistrationIdempotencyKey",
                table: "Stores");

            migrationBuilder.DropColumn(
                name: "RegistrationIdempotencyKey",
                table: "Stores");
        }
    }
}

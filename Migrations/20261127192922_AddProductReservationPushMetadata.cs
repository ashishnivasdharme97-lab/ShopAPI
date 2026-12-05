using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddProductReservationPushMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "RejectionReason",
                table: "ProductReservations",
                newName: "Reason");

            migrationBuilder.AddColumn<string>(
                name: "CustomerName",
                table: "ProductReservations",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                """
                UPDATE "ProductReservations" AS reservation
                SET "CustomerName" = "Users"."Name"
                FROM "Users"
                WHERE reservation."UserId" = "Users"."Id";
                """);

            migrationBuilder.AddColumn<string>(
                name: "NotificationType",
                table: "Notifications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReservationId",
                table: "Notifications",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CustomerName",
                table: "ProductReservations");

            migrationBuilder.DropColumn(
                name: "NotificationType",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ReservationId",
                table: "Notifications");

            migrationBuilder.RenameColumn(
                name: "Reason",
                table: "ProductReservations",
                newName: "RejectionReason");
        }
    }
}

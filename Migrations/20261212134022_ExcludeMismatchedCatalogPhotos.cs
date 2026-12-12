using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopAPI.Migrations
{
    /// <inheritdoc />
    public partial class ExcludeMismatchedCatalogPhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 69,
                column: "ImagePath",
                value: "catalog/0069.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 70,
                column: "ImagePath",
                value: "catalog/0070.svg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 73,
                column: "ImagePath",
                value: "catalog/0073.svg");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 69,
                column: "ImagePath",
                value: "catalog/0069.jpg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 70,
                column: "ImagePath",
                value: "catalog/0070.jpg");

            migrationBuilder.UpdateData(
                table: "ProductCatalogItems",
                keyColumn: "Id",
                keyValue: 73,
                column: "ImagePath",
                value: "catalog/0073.jpg");
        }
    }
}

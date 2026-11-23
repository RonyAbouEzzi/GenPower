using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DieselManagement.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class DistancePricing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "DispatchLatitude",
                table: "diesel_prices",
                type: "double",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispatchLocation",
                table: "diesel_prices",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DispatchLongitude",
                table: "diesel_prices",
                type: "double",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PerKilometre",
                table: "diesel_prices",
                type: "decimal(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "DispatchLocation",
                table: "diesel_orders",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DistanceKm",
                table: "diesel_orders",
                type: "decimal(14,3)",
                precision: 14,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GeneratorName",
                table: "diesel_orders",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DispatchLatitude",
                table: "diesel_prices");

            migrationBuilder.DropColumn(
                name: "DispatchLocation",
                table: "diesel_prices");

            migrationBuilder.DropColumn(
                name: "DispatchLongitude",
                table: "diesel_prices");

            migrationBuilder.DropColumn(
                name: "PerKilometre",
                table: "diesel_prices");

            migrationBuilder.DropColumn(
                name: "DispatchLocation",
                table: "diesel_orders");

            migrationBuilder.DropColumn(
                name: "DistanceKm",
                table: "diesel_orders");

            migrationBuilder.DropColumn(
                name: "GeneratorName",
                table: "diesel_orders");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GenPower.Client.Infrastructure.Fuel.Migrations
{
    /// <inheritdoc />
    public partial class GeneratorDeliveryQuotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The management generator is schema-first and lives in the same GenPower database.
            foreach (var name in new[] { "FuelLatitude", "FuelLongitude" })
                migrationBuilder.AddColumn<double>(name, "generators", type: "double", nullable: true);

            foreach (var name in new[] { "TankLitres", "FuelLitres", "BurnLitresPerHour" })
                migrationBuilder.AddColumn<decimal>(name, "generators", type: "decimal(14,3)", precision: 14, scale: 3, nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DispatchLatitude",
                table: "fuel_prices",
                type: "double",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispatchLocation",
                table: "fuel_prices",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DispatchLongitude",
                table: "fuel_prices",
                type: "double",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PerKilometre",
                table: "fuel_prices",
                type: "decimal(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PriceId",
                table: "fuel_prices",
                type: "varchar(36)",
                maxLength: 36,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispatchLocation",
                table: "fuel_orders",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DistanceKm",
                table: "fuel_orders",
                type: "decimal(14,3)",
                precision: 14,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GeneratorId",
                table: "fuel_orders",
                type: "varchar(36)",
                maxLength: 36,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GeneratorName",
                table: "fuel_orders",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var name in new[] { "FuelLatitude", "FuelLongitude", "TankLitres", "FuelLitres", "BurnLitresPerHour" })
                migrationBuilder.DropColumn(name, "generators");

            migrationBuilder.DropColumn(
                name: "DispatchLatitude",
                table: "fuel_prices");

            migrationBuilder.DropColumn(
                name: "DispatchLocation",
                table: "fuel_prices");

            migrationBuilder.DropColumn(
                name: "DispatchLongitude",
                table: "fuel_prices");

            migrationBuilder.DropColumn(
                name: "PerKilometre",
                table: "fuel_prices");

            migrationBuilder.DropColumn(
                name: "PriceId",
                table: "fuel_prices");

            migrationBuilder.DropColumn(
                name: "DispatchLocation",
                table: "fuel_orders");

            migrationBuilder.DropColumn(
                name: "DistanceKm",
                table: "fuel_orders");

            migrationBuilder.DropColumn(
                name: "GeneratorId",
                table: "fuel_orders");

            migrationBuilder.DropColumn(
                name: "GeneratorName",
                table: "fuel_orders");
        }
    }
}

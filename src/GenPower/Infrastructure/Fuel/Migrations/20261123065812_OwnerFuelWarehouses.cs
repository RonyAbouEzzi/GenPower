using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GenPower.Client.Infrastructure.Fuel.Migrations
{
    /// <inheritdoc />
    public partial class OwnerFuelWarehouses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WarehouseId",
                table: "fuel_orders",
                type: "varchar(36)",
                maxLength: 36,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WarehouseName",
                table: "fuel_orders",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "fuel_warehouses",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    OwnerId = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "varchar(480)", maxLength: 480, nullable: false),
                    Latitude = table.Column<double>(type: "double", nullable: false),
                    Longitude = table.Column<double>(type: "double", nullable: false),
                    UnallocatedLitres = table.Column<decimal>(type: "decimal(14,3)", precision: 14, scale: 3, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fuel_warehouses", x => x.Id);
                    table.CheckConstraint("CK_fuel_warehouse_unallocated", "UnallocatedLitres >= 0");
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "fuel_stock_movements",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    WarehouseId = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    TankPosition = table.Column<int>(type: "int", nullable: true),
                    OrderId = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: true),
                    TransferId = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: true),
                    GeneratorName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true),
                    ActorId = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: true),
                    Kind = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false),
                    Litres = table.Column<decimal>(type: "decimal(14,3)", precision: 14, scale: 3, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fuel_stock_movements", x => x.Id);
                    table.CheckConstraint("CK_fuel_stock_movement_litres", "Litres > 0");
                    table.ForeignKey(
                        name: "FK_fuel_stock_movements_fuel_warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "fuel_warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "fuel_storage_tanks",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    WarehouseId = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    CapacityLitres = table.Column<decimal>(type: "decimal(14,3)", precision: 14, scale: 3, nullable: false),
                    StoredLitres = table.Column<decimal>(type: "decimal(14,3)", precision: 14, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fuel_storage_tanks", x => x.Id);
                    table.CheckConstraint("CK_fuel_storage_tank_capacity", "CapacityLitres > 0 AND StoredLitres >= 0 AND StoredLitres <= CapacityLitres");
                    table.ForeignKey(
                        name: "FK_fuel_storage_tanks_fuel_warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "fuel_warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_fuel_orders_WarehouseId",
                table: "fuel_orders",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_fuel_stock_movements_WarehouseId_CreatedAt",
                table: "fuel_stock_movements",
                columns: new[] { "WarehouseId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_fuel_stock_movements_WarehouseId_TransferId",
                table: "fuel_stock_movements",
                columns: new[] { "WarehouseId", "TransferId" });

            migrationBuilder.CreateIndex(
                name: "IX_fuel_storage_tanks_WarehouseId_Position",
                table: "fuel_storage_tanks",
                columns: new[] { "WarehouseId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_fuel_warehouses_OwnerId_Name",
                table: "fuel_warehouses",
                columns: new[] { "OwnerId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_fuel_orders_fuel_warehouses_WarehouseId",
                table: "fuel_orders",
                column: "WarehouseId",
                principalTable: "fuel_warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_fuel_orders_fuel_warehouses_WarehouseId",
                table: "fuel_orders");

            migrationBuilder.DropTable(
                name: "fuel_stock_movements");

            migrationBuilder.DropTable(
                name: "fuel_storage_tanks");

            migrationBuilder.DropTable(
                name: "fuel_warehouses");

            migrationBuilder.DropIndex(
                name: "IX_fuel_orders_WarehouseId",
                table: "fuel_orders");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "fuel_orders");

            migrationBuilder.DropColumn(
                name: "WarehouseName",
                table: "fuel_orders");
        }
    }
}

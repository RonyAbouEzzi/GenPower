using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GenPower.Client.Infrastructure.Fuel.Migrations
{
    /// <inheritdoc />
    public partial class TankMaintenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RemovedAt",
                table: "fuel_storage_tanks",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Version",
                table: "fuel_storage_tanks",
                type: "bigint",
                nullable: false,
                defaultValue: 1L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RemovedAt",
                table: "fuel_storage_tanks");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "fuel_storage_tanks");
        }
    }
}

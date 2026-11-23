using GenPower.Admin.Fuel;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GenPower.Client.Infrastructure.Fuel.Migrations;

[DbContext(typeof(FuelDbContext))]
[Migration("20261123100000_GeneratorRuntimeTracking")]
public sealed class GeneratorRuntimeTracking : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The management generator is schema-first in the same GenPower database.
        migrationBuilder.AddColumn<decimal>("RuntimeFuelLitres", "generators",
            type: "decimal(17,6)", precision: 17, scale: 6, nullable: true);
        migrationBuilder.AddColumn<DateTime>("FuelTrackingSinceUtc", "generators",
            type: "datetime(6)", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("FuelTrackingSinceUtc", "generators");
        migrationBuilder.DropColumn("RuntimeFuelLitres", "generators");
    }
}

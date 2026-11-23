using GenPower.Admin.Fuel;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GenPower.Client.Infrastructure.Fuel.Migrations;

[DbContext(typeof(FuelDbContext))]
[Migration("20261123101500_AutomaticGeneratorRuntime")]
public sealed class AutomaticGeneratorRuntime : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE generators SET FuelTrackingSinceUtc = UTC_TIMESTAMP(6)
            WHERE IsActive = 1 AND FuelLitres IS NOT NULL AND BurnLitresPerHour > 0 AND FuelTrackingSinceUtc IS NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Active estimates are also valid in versions with manual tracking.
    }
}

using GenPower.Admin.Fuel;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GenPower.Client.Infrastructure.Fuel.Migrations;

[DbContext(typeof(FuelDbContext))]
[Migration("20261202120000_FuelStripeCheckout")]
public sealed class FuelStripeCheckout : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("Method", "fuel_payments", type: "varchar(255)", maxLength: 255,
            nullable: false, defaultValue: "Simulation");
        migrationBuilder.AddColumn<string>("ProviderSessionId", "fuel_payments", type: "varchar(255)", maxLength: 255,
            nullable: true);
        migrationBuilder.AddColumn<DateTime>("CheckoutStartedAt", "fuel_payments", type: "datetime(6)", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("CheckoutStartedAt", "fuel_payments");
        migrationBuilder.DropColumn("ProviderSessionId", "fuel_payments");
        migrationBuilder.DropColumn("Method", "fuel_payments");
    }
}

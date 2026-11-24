using GenPower.Admin.Fuel;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GenPower.Client.Infrastructure.Fuel.Migrations;

[DbContext(typeof(FuelDbContext))]
[Migration("20261124130000_ManagementBusinessNames")]
public sealed class ManagementBusinessNames : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE management_asp_net_users ADD COLUMN BusinessName varchar(100) NULL;");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE management_asp_net_users DROP COLUMN BusinessName;");
}

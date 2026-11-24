using GenPower.Admin.Fuel;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GenPower.Client.Infrastructure.Fuel.Migrations;

[DbContext(typeof(FuelDbContext))]
[Migration("20261124120000_CollectionAndLocalDelivery")]
public sealed class CollectionAndLocalDelivery : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE OR REPLACE SQL SECURITY INVOKER VIEW collector_invoices AS
            SELECT DISTINCT ca.CollectorId, i.Id AS InvoiceId, i.SubscriptionId, i.CustomerId
            FROM collector_areas ca
            JOIN management_asp_net_users u ON u.Id = ca.CollectorId
            JOIN areas a ON a.Id = ca.AreaId AND a.ManagerId = u.ManagerId AND a.IsActive = 1
            JOIN generator_coverage gc ON gc.AreaId = a.Id
            JOIN invoices i ON i.GeneratorId = gc.GeneratorId AND i.ManagerId = a.ManagerId
            JOIN customers c ON c.Id = i.CustomerId
            WHERE CASE
                WHEN c.Latitude BETWEEN -90 AND 90 AND c.Longitude BETWEEN -180 AND 180
                    AND a.Latitude BETWEEN -90 AND 90 AND a.Longitude BETWEEN -180 AND 180
                    AND a.RadiusMeters BETWEEN 1 AND 100000
                THEN ST_Distance_Sphere(POINT(IF(c.Longitude = -180, 180, c.Longitude), c.Latitude),
                         POINT(IF(a.Longitude = -180, 180, a.Longitude), a.Latitude), 6371008.8) <= a.RadiusMeters + 0.01
                ELSE c.Latitude IS NULL AND c.Longitude IS NULL AND c.AreaId = a.Id
            END;
            """);
        migrationBuilder.Sql("""
            ALTER TABLE genpower_local_outbox
            ADD COLUMN NextAttemptAt datetime(6) NULL,
            ADD COLUMN DeadLetteredAt datetime(6) NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP VIEW IF EXISTS collector_invoices;");
        migrationBuilder.Sql("ALTER TABLE genpower_local_outbox DROP COLUMN NextAttemptAt, DROP COLUMN DeadLetteredAt;");
    }
}

using GenPower.Admin.Fuel;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GenPower.Client.Infrastructure.Fuel.Migrations;

[DbContext(typeof(FuelDbContext))]
[Migration("20261202100000_PlanGeneratorAssignments")]
public sealed class PlanGeneratorAssignments : Migration
{
    public const string BackfillSql = """
        UPDATE plans p
        LEFT JOIN (
            SELECT PlanId, MIN(GeneratorId) AS GeneratorId, COUNT(DISTINCT GeneratorId) AS GeneratorCount
            FROM (
                SELECT PlanId, GeneratorId FROM subscriptions
                UNION ALL
                SELECT RequestedPlanId AS PlanId, GeneratorId FROM plan_change_requests
                WHERE GeneratorId IS NOT NULL AND Action <> 'Cancel' AND Status IN ('Pending', 'Approved')
            ) plan_history
            GROUP BY PlanId
        ) referenced ON referenced.PlanId = p.Id
        LEFT JOIN (
            SELECT ManagerId, MIN(Id) AS GeneratorId
            FROM generators
            WHERE ManagerId IS NOT NULL
            GROUP BY ManagerId
            HAVING COUNT(*) = 1
        ) sole ON sole.ManagerId = p.ManagerId
        INNER JOIN generators g
            ON g.Id = CASE
                WHEN referenced.GeneratorCount = 1 THEN referenced.GeneratorId
                WHEN referenced.GeneratorCount IS NULL THEN sole.GeneratorId
            END
            AND g.ManagerId <=> p.ManagerId
        SET p.GeneratorId = g.Id
        WHERE p.GeneratorId IS NULL;

        UPDATE plan_copies c INNER JOIN plans p ON p.Id = c.Id
        SET c.GeneratorId = p.GeneratorId
        WHERE p.GeneratorId IS NOT NULL;

        INSERT INTO plan_copies (Id, Name, BillingType, Amps, PricePerKwh, FixedMonthlyAmount, IsActive, ManagerId, Maintenance, ImageUrl, GeneratorId)
        SELECT p.Id, p.Name, p.BillingType, p.Amps, p.PricePerKwh, p.FixedMonthlyAmount, p.IsActive, p.ManagerId, p.Maintenance, p.ImageUrl, p.GeneratorId
        FROM plans p LEFT JOIN plan_copies c ON c.Id = p.Id
        WHERE c.Id IS NULL AND p.GeneratorId IS NOT NULL;
        """;

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE plans ADD COLUMN GeneratorId varchar(36) NULL,
                ADD CONSTRAINT FK_Plans_Generator FOREIGN KEY (GeneratorId) REFERENCES generators(Id) ON DELETE RESTRICT;
            ALTER TABLE plan_copies ADD COLUMN GeneratorId varchar(36) NULL;
            """);
        migrationBuilder.Sql(BackfillSql);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE plan_copies DROP COLUMN GeneratorId;
            ALTER TABLE plans DROP FOREIGN KEY FK_Plans_Generator, DROP COLUMN GeneratorId;
            """);
}

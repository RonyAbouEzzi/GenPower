-- Apply once after 20261109_manager_areas.sql. Retains every existing account and business record.
ALTER TABLE GenPowerAdminDb.areas ADD COLUMN ManagerId varchar(255) NULL;
-- Infer an owner only when all covering generators have the same assigned Manager.
UPDATE GenPowerAdminDb.areas a
JOIN (
    SELECT c.AreaId, MIN(g.ManagerId) AS ManagerId
    FROM GenPowerAdminDb.generator_coverage c
    JOIN GenPowerAdminDb.generators g ON g.Id=c.GeneratorId
    GROUP BY c.AreaId
    HAVING COUNT(*)=COUNT(g.ManagerId) AND COUNT(DISTINCT g.ManagerId)=1
) owners ON owners.AreaId=a.Id
SET a.ManagerId=owners.ManagerId
WHERE a.ManagerId IS NULL;
-- Areas without an unambiguous owner remain Admin-only until Admin assigns a Manager.
-- No database reset, account/password change, queue purge or demo seeding is performed.

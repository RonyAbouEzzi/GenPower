-- Stop both applications before applying. Existing data and financial snapshots are preserved.
-- Re-running this migration is safe. Fresh schema scripts already include ImageUrl.
SET @genpower_plan_image_ddl = IF(
    (SELECT COUNT(*) FROM information_schema.columns WHERE table_schema='GenPowerAdminDb' AND table_name='plans' AND column_name='ImageUrl') = 0,
    'ALTER TABLE GenPowerAdminDb.plans ADD COLUMN ImageUrl varchar(2048) NULL', 'DO 0');
PREPARE genpower_plan_image_statement FROM @genpower_plan_image_ddl;
EXECUTE genpower_plan_image_statement;
DEALLOCATE PREPARE genpower_plan_image_statement;

SET @genpower_plan_image_ddl = IF(
    (SELECT COUNT(*) FROM information_schema.columns WHERE table_schema='GenPowerClientDb' AND table_name='plan_copies' AND column_name='ImageUrl') = 0,
    'ALTER TABLE GenPowerClientDb.plan_copies ADD COLUMN ImageUrl varchar(2048) NULL', 'DO 0');
PREPARE genpower_plan_image_statement FROM @genpower_plan_image_ddl;
EXECUTE genpower_plan_image_statement;
DEALLOCATE PREPARE genpower_plan_image_statement;

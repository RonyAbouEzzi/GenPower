-- Apply once after the manager/service-area ownership updates. No coordinates are guessed or invented.
ALTER TABLE GenPowerAdminDb.areas ADD COLUMN Latitude double NULL, ADD COLUMN Longitude double NULL, ADD COLUMN RadiusMeters int NULL;
ALTER TABLE GenPowerAdminDb.areas DROP INDEX Name, ADD UNIQUE KEY UX_Areas_ManagerName(ManagerId,Name);
ALTER TABLE GenPowerAdminDb.customers ADD COLUMN Latitude double NULL, ADD COLUMN Longitude double NULL;
ALTER TABLE GenPowerClientDb.area_copies ADD COLUMN Latitude double NULL, ADD COLUMN Longitude double NULL, ADD COLUMN RadiusMeters int NULL;
ALTER TABLE GenPowerClientDb.customer_profiles ADD COLUMN Latitude double NULL, ADD COLUMN Longitude double NULL;
-- Existing labels, accounts, subscriptions, invoice/payment history and legacy AreaId fields are retained.
-- Managers configure the old areas on the map; unassigned residents choose their actual location in My profile.

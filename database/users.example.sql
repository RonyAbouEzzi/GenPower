-- Run as a schema administrator AFTER client.sql and admin.sql.
-- Replace both example passwords before execution. Apps never use root.
CREATE USER IF NOT EXISTS 'genpower_client'@'localhost' IDENTIFIED BY 'CHANGE_CLIENT_PASSWORD';
CREATE USER IF NOT EXISTS 'genpower_admin'@'localhost' IDENTIFIED BY 'CHANGE_ADMIN_PASSWORD';
GRANT SELECT, INSERT, UPDATE, DELETE ON GenPowerClientDb.* TO 'genpower_client'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE ON GenPowerAdminDb.* TO 'genpower_admin'@'localhost';
-- No cross-database permissions are granted.

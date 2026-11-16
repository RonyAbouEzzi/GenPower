-- Replace placeholders locally. Run using a maintenance account.
CREATE USER 'genpower_app'@'localhost' IDENTIFIED BY 'YOUR_PRIVATE_GENPOWER_PASSWORD';
CREATE USER 'diesel_app'@'localhost' IDENTIFIED BY 'YOUR_PRIVATE_DIESEL_PASSWORD';
GRANT SELECT,INSERT,UPDATE,DELETE ON GenPowerDb.* TO 'genpower_app'@'localhost';
GRANT SELECT,INSERT,UPDATE,DELETE ON DieselSupplyDb.* TO 'diesel_app'@'localhost';

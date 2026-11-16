#!/bin/bash
set -eu
case "$GENPOWER_DB_PASSWORD$DIESEL_DB_PASSWORD" in *[!a-zA-Z0-9]*) echo "Use letters and digits for the two application database passwords." >&2; exit 1;; esac
MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql --user=root <<SQL
CREATE USER IF NOT EXISTS 'genpower_app'@'%' IDENTIFIED BY '$GENPOWER_DB_PASSWORD';
CREATE USER IF NOT EXISTS 'diesel_app'@'%' IDENTIFIED BY '$DIESEL_DB_PASSWORD';
GRANT SELECT,INSERT,UPDATE,DELETE ON GenPowerDb.* TO 'genpower_app'@'%';
GRANT SELECT,INSERT,UPDATE,DELETE ON DieselSupplyDb.* TO 'diesel_app'@'%';
SQL

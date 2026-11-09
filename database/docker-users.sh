#!/bin/bash
# Sourced by the official MySQL initialization entrypoint on a fresh volume.
set -eu
for password in "$CLIENT_DB_PASSWORD" "$ADMIN_DB_PASSWORD"; do
  case "$password" in *[!a-zA-Z0-9]*|'') echo "Database passwords must contain only letters and digits for this demo initializer." >&2; exit 1;; esac
done
docker_process_sql <<SQL
CREATE USER 'genpower_client'@'%' IDENTIFIED BY '${CLIENT_DB_PASSWORD}';
CREATE USER 'genpower_admin'@'%' IDENTIFIED BY '${ADMIN_DB_PASSWORD}';
GRANT SELECT, INSERT, UPDATE, DELETE ON GenPowerClientDb.* TO 'genpower_client'@'%';
GRANT SELECT, INSERT, UPDATE, DELETE ON GenPowerAdminDb.* TO 'genpower_admin'@'%';
SQL

# Preserve an existing GenPower installation

The previous system used `GenPowerAdminDb` and `GenPowerClientDb`. The combined host uses **GenPowerDb**. DieselFlow uses a new, independent **DieselSupplyDb**. The legacy databases are retained.

1. Stop the old GenPower hosts so that no new changes arrive during the copy.
2. Back up both legacy MySQL databases with mysqldump. Back up the private settings, Stripe settings and both App_Data directories, including meter photos and data-protection keys. Keep backups outside Git.
3. Run `database/genpower.sql` and `database/diesel.sql` in Workbench against a fresh target installation. Do not drop the legacy databases. Do not import into an already active target database.
4. Set the private environment variables `GENPOWER_SOURCE_ADMIN`, `GENPOWER_SOURCE_CLIENT` and `GENPOWER_TARGET_DB` to the three MySQL connection strings. The target connection must name GenPowerDb and must not point to either source.
5. Run `dotnet run --project tools/GenPower.Database -- merge-legacy .` from the solution directory. The tool reads source tables, copies all fields using parameters, checks that destination business tables are empty, detects conflicting event IDs and commits the copy with a migration marker. A repeat run sees the marker and leaves data unchanged. Source databases are never modified.
6. Merge private management settings such as OCR into `src/Genpower.clientapp/appsettings.Local.json`, preserving resident settings and `appsettings.Stripe.local.json`. Change its DefaultConnection to GenPowerDb. Existing local MySQL credentials can remain as configured.
7. Copy the old management meter-photo storage into the combined host's App_Data storage without overwriting different existing files. Preserve a backup. Point the supplier web host at DieselSupplyDb and configure its private first administrator.
8. Launch **GenPower + DieselFlow**. Resident routes remain at port 5101; old manager/admin pages are at port 5101 under `/Management`. Sign in again using existing passwords. The old port 5102 is now DieselFlow.

## Table changes

Management Identity tables have the `management_asp_net_` prefix; resident Identity tables have the `resident_asp_net_` prefix. IDs and password hashes are copied unchanged, so two old accounts sharing an email stay separate. Management business tables retain their names. Resident requests become `resident_plan_requests` and resident catalogue state becomes `resident_catalogue_states`.

The old outboxes combine into `genpower_local_outbox`, and processed event IDs combine into `genpower_local_processed`. Their immutable message content is checked when an ID appears twice. Published outbox entries that have no imported processed key are requeued for local delivery, so an event waiting in an old RabbitMQ inbox is not lost during the switch. Old broker queues are retained for inspection; the new app no longer consumes them. Message logs remain separate (`management_message_logs` and `resident_message_logs`). Fuel integration uses its own `fuel_*` records. The full map is `database/legacy-table-map.json`.

The migration is a data copy inside a transaction after fresh schema creation. If copying fails, the target transaction rolls back. The schema and the empty migration history table may already exist, but no successful marker is written. Fix the reported mismatch before trying again. Do not point a running app at a partially prepared target.

If rollback to the old installation is necessary, stop the new hosts and use the backed-up source code/configuration with the unchanged legacy databases. Changes made after switching to GenPowerDb are not automatically copied back; retain a backup of that database before any rollback.

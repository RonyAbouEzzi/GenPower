# MySQL schemas

Use MySQL 8.0+ and Workbench. Fresh setup: execute `genpower.sql` and `diesel.sql` once, in that order. Existing GenPower setup: follow `../docs/MIGRATION.md`; preserve both source databases and private files.

`admin.sql` and `client.sql` describe the two **legacy** databases and are retained for migration fixtures and reference. They are not the runtime database setup for the combined host. `genpower.base.sql` contains preserved schema-first tables; `fuel.generated.sql` and `diesel.generated.sql` are model exports used to construct the complete current scripts. `legacy-table-map.json` documents the offline data copy.

Fuel and supplier EF migrations/snapshots live with their respective contexts. Workbench scripts include the matching EF history markers. The new tables have foreign keys, unique business keys, non-negative stock/capacity checks and optimistic version checks. Supplier invoice totals and delivered prices are snapshots.

`users.example.sql` describes separate application users. Runtime apps access only their own business database. The workstation may continue using its existing private MySQL root settings for local testing, as requested by the project owner.

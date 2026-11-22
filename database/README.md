# MySQL schemas

Use MySQL 8.0+ and Workbench. Fresh setup: execute `genpower.sql` and `diesel.sql` once, in that order. Existing GenPower setup: follow `../docs/MIGRATION.md`; preserve both source databases and private files.

`admin.sql` and `client.sql` describe the two **legacy** databases and are retained for migration fixtures and reference. They are not the runtime database setup for the combined host. `genpower.base.sql` contains preserved schema-first tables; `fuel.generated.sql` and `diesel.generated.sql` are model exports used to construct the complete current scripts. `legacy-table-map.json` documents the offline data copy.

Fuel and supplier EF migrations/snapshots live with their respective contexts. Workbench scripts include the matching EF history markers. The new tables have foreign keys, unique business keys, non-negative stock/capacity checks and optimistic version checks. Supplier invoice totals and delivered prices are snapshots.

`users.example.sql` describes separate application users. Runtime apps access only their own business database. The workstation may continue using its existing private MySQL root settings for local testing, as requested by the project owner.

## Distance-priced diesel orders

For an existing installation, apply the new EF migrations to each database. Set `GENPOWER_DESIGN_CONNECTION` and `DIESEL_DESIGN_CONNECTION` privately to the corresponding MySQL connections with schema-upgrade access, then run from the solution directory:

```powershell
dotnet tool restore
dotnet ef database update --project src/Genpower.clientapp --context FuelDbContext
dotnet ef database update --project src/diesel.adminapp --context DieselDbContext
```

In DieselFlow Pricing, publish the base fee, per-kilometre rate, and the OpenStreetMap link for the supplier's dispatch point. GenPower receives the catalogue through RabbitMQ. Fuel levels in GenPower are manual readings, and delivery fees for new integrated orders use straight-line distance. Existing orders retain their stored fees. Direct DieselFlow orders use the published base delivery fee.

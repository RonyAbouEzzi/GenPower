# MySQL schemas

Use MySQL 8.0+ and Workbench. Fresh setup: execute `genpower.sql` and `diesel.sql` once, in that order. Existing GenPower setup: follow `../docs/MIGRATION.md`; preserve both source databases and private files.

`admin.sql` and `client.sql` describe the two **legacy** databases and are retained for migration fixtures and reference. They are not the runtime database setup for the combined host. `genpower.base.sql` contains preserved schema-first tables; `fuel.generated.sql` and `diesel.generated.sql` are model exports used to construct the complete current scripts. `legacy-table-map.json` documents the offline data copy.

Fuel and supplier EF migrations/snapshots live with their respective contexts. Workbench scripts include the matching EF history markers. The new tables have foreign keys, unique business keys, non-negative stock/capacity checks and optimistic version checks. Supplier invoice totals and delivered prices are snapshots.

`users.example.sql` describes separate application users. Runtime apps access only their own business database. The workstation may continue using its existing private MySQL root settings for local testing, as requested by the project owner.

## Distance-priced diesel orders

For an existing installation, apply the new EF migrations to each database. Set `GENPOWER_DESIGN_CONNECTION` and `DIESEL_DESIGN_CONNECTION` privately to the corresponding MySQL connections with schema-upgrade access, then run from the solution directory:

```powershell
dotnet tool restore
dotnet ef database update --project src/GenPower --context FuelDbContext
dotnet ef database update --project src/DieselFlow --context DieselDbContext
```

In DieselFlow Pricing, publish the base fee, per-kilometre rate, and the OpenStreetMap link for the supplier's dispatch point. GenPower receives the catalogue through RabbitMQ. Delivery fees for new integrated orders use straight-line distance from that point to the owner's warehouse. Existing orders retain their stored fees. Direct DieselFlow orders use the published base delivery fee.

The GenPower migrations `OwnerFuelWarehouses` and `TankMaintenance` add owner warehouses, storage tanks and tank history. In **Warehouses**, set the delivery address and pin, then add or edit each tank's capacity and current stock. Empty tanks can be removed once enough space remains for open deliveries. Supplier delivery updates add actual delivered litres to active tanks in tank number order. Record refuelling from the warehouse to update tank and generator balances together. Historical generator orders and onboard fuel levels carry over.

The GenPower `GeneratorRuntimeTracking` and `AutomaticGeneratorRuntime` migrations persist the runtime estimate and initialize it for active generators with a fuel reading and hourly burn rate. GenPower estimates continuous fuel use at that rate while the generator is active. Enter a fresh tank reading to recalibrate the estimate.

For an existing combined GenPower database, apply `CollectionAndLocalDelivery` before starting the updated GenPower app. Set `GENPOWER_DESIGN_CONNECTION` to the GenPower MySQL connection string and run `dotnet ef database update --project src/GenPower/Genpower.clientapp.csproj --context FuelDbContext`. Fresh installs already include this migration in `genpower.sql`.

The same command applies `ManagementBusinessNames` to existing databases. Older manager accounts use their saved display name as the business label until they have a separate business name. Back up `App_Data/PlanImages` alongside the GenPower database. Plan records store URLs that reference the files in that directory.

The `PlanGeneratorAssignments` migration links existing plans when their subscription and request records identify a single generator, or when the owner has a single generator and the plan has no assignment history. Plans with an unclear assignment show **Unassigned** in the management catalogue. Set their generator in **Edit** to offer them to new residents.

The `FuelStripeCheckout` GenPower migration adds the checkout reference and payment method to existing diesel invoice payment records. Apply it with the same `FuelDbContext` command before running the updated app. Fresh installs include these columns in `genpower.sql`.

## Collector assignments and monthly collections

For an existing GenPower database, select `GenPowerDb` in Workbench and run `migrations/20261123_collector_workflow.sql` before starting the updated app. Fresh setups include this schema. Managers assign collectors to active service areas in **Team accounts**. Collector access follows the subscriber pin, the generator's coverage and the collector's assignments. A legacy subscriber without a pin can still appear if their saved area matches, with directions available once a pin is saved.

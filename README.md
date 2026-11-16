# GenPower & DieselFlow

Two independent ASP.NET Core MVC applications for electricity subscriptions and diesel supply in Lebanon.

| Application | Responsibilities | Local address | Database |
| --- | --- | --- | --- |
| **Genpower.clientapp** | Existing resident portal and generator-owner operations in one web host | http://localhost:5101 | GenPowerDb |
| **diesel.adminapp (DieselFlow)** | Independent supplier: direct customers, inventory, orders, dispatch, drivers, invoices, payments and reports | http://localhost:5102 | DieselSupplyDb |

GenPower's existing management pages are under **`/Management`**, with management sign-in at **`/Management/Account/Login`**. Resident addresses remain unchanged. `src/Genpower.clientapp` is one MVC project containing both resident and management controllers, data, services, models and views. Management controllers sit under `Controllers/Management`; their views use the standard `Areas/Management/Views` layout. The supplier is one MVC project under `src/diesel.adminapp`, with its data, business services and models included in that project. Each app has one `.csproj` and one `Program.cs`.

The existing `GenPower.Contracts`, `GenPower.Documents` and `GenPower.Messaging` folders contain shared libraries used by the two apps.

Resident and management accounts retain separate identity tables and sign-in cookies inside GenPower. This preserves existing IDs, password hashes and accounts even when the same email exists in both old portals.

![Architecture](docs/architecture.svg)

## Run locally

Requirements: .NET 10 SDK, MySQL 8.0+, MySQL Workbench, and RabbitMQ with its management plugin. Both applications use MySQL and EF Core; SQL Server is not required.

1. For a **fresh installation**, run `database/genpower.sql` and `database/diesel.sql` in Workbench. For an **existing GenPower installation**, follow [the preservation and migration guide](docs/MIGRATION.md) before starting the combined host.
2. Create private `appsettings.Local.json` files beside the two web projects. Examples are in [SETUP.md](docs/SETUP.md). Existing Stripe and OCR settings stay private.
3. Set the supplier bootstrap administrator email/password locally. On a fresh GenPower database, set its management bootstrap administrator too. Bootstrap creates an administrator only when none exists.
4. Run `dotnet restore GenPower.sln` and `dotnet build GenPower.sln -m:1`.
5. Select **GenPower + DieselFlow** in Visual Studio or VS Code. Alternatively run `scripts/Start-Local.ps1 -App GenPower` and `scripts/Start-Local.ps1 -App DieselFlow` in separate terminals.

Stop running app instances before rebuilding to avoid Windows locking the output DLLs. Application data is not cleared by rebuilding.

## Supplier setup and daily work

The supplier administrator creates a warehouse, tank, incoming stock, employee accounts and a delivery truck. A Manager publishes a price. Direct customers can register and place orders; GenPower owners order from **Management → Diesel supply**, with no second supplier login.

Approval reserves available stock. A Manager schedules a truck and driver; the assigned warehouse records physical loading. The assigned driver progresses through In Transit, Arrived and Delivered, recording the actual quantity. Undelivered fuel remains on the truck until a warehouse employee records its return. Partial deliveries can be completed in further trips.

Each actual delivery creates one invoice, with the delivery fee charged once per order. Cash and simulated online payments support partial, failed and pending results. Credits/refunds retain the original invoice total. Price changes apply to new orders. PDF invoices and filtered PDF/Excel reports are available.

## Roles and integrations

DieselFlow has Admin, Manager, Warehouse Employee, Delivery Driver and Customer roles. Controllers and business services enforce permissions, ownership, warehouse scope and driver assignments. Employee deactivation and role changes invalidate sessions. Forms validate on both client and server and require antiforgery tokens.

The two businesses exchange events **only through RabbitMQ**. Each keeps its own database, transactional outbox, duplicate inbox keys, logs and dead-letter queue. Either app can operate while the other is offline. GenPower's resident/management coordination happens locally within its own host and database.

Existing GenPower Stripe checkout, map coverage, OCR, plans, maintenance pricing, invoices and collector workflows remain in the combined application. DieselFlow payments are clearly labeled simulations. Forecasting uses the Nixtla TimeGPT API when configured; missing/unavailable API access is labeled as a local statistical estimate, and insufficient history produces no invented forecast.

See [setup](docs/SETUP.md), [migration](docs/MIGRATION.md), [message contracts](docs/MESSAGE-CATALOGUE.md), [architecture](docs/ARCHITECTURE.md) and [testing](docs/TESTING.md) and [verification results](docs/VERIFICATION.md). `docker compose up --build` provides a separate fresh demonstration environment after replacing `.env.example` values; it does not import an existing workstation database.

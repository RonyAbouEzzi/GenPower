# GenPower & DieselFlow

Two independent ASP.NET Core MVC applications for electricity subscriptions and diesel supply in Lebanon.

| Application | Responsibilities | Local address | Database |
| --- | --- | --- | --- |
| **GenPower** | Resident portal and generator-owner operations | http://localhost:5101 | GenPowerDb |
| **DieselFlow** | Supplier portal for customers, inventory, orders, deliveries, invoicing and reports | http://localhost:5102 | DieselSupplyDb |

GenPower's management pages are under **`/Management`**, with management sign-in at **`/Management/Account/Login`**. The management controllers, view models, and views are grouped under `src/GenPower/Areas/Management`.

```text
src/
├── GenPower/                      Genpower.clientapp.csproj
├── DieselFlow/                    diesel.adminapp.csproj
└── Shared/
    ├── Contracts/                 RabbitMQ messages and common value rules
    ├── Documents/                 PDF and spreadsheet exports
    └── Messaging/                 RabbitMQ transport and hosted services
```

Each app has one MVC project and one `Program.cs`. See the [architecture guide](docs/ARCHITECTURE.md) for the responsibilities of each layer.

The existing `GenPower.Contracts`, `GenPower.Documents` and `GenPower.Messaging` folders contain shared libraries used by the two apps.

Resident and management accounts retain separate identity tables inside GenPower. Both apps issue signed JWTs in their HttpOnly sign-in cookies. GenPower validates separate audiences for the resident portal and the management workspace, and each app enforces roles and record ownership on the server. This preserves existing IDs, password hashes and accounts even when the same email exists in both old portals.

GenPower keeps its JWT implementation under `Security/Jwt`. DieselFlow keeps its JWT implementation under `Infrastructure/Authentication`. Each app stores its signing key under its own `App_Data/Keys` alongside its Data Protection keys. Keep those directories private and persistent.

![Architecture](docs/architecture.svg)

## Run locally

Requirements: .NET 10 SDK, MySQL 8.0+, MySQL Workbench, and RabbitMQ with its management plugin. Both applications use MySQL and EF Core; SQL Server is not required.

1. For a **fresh installation**, run `database/genpower.sql` and `database/diesel.sql` in Workbench. For an **existing GenPower installation**, follow [the preservation and migration guide](docs/MIGRATION.md) before starting the combined host.
2. Create private `appsettings.Local.json` files beside the two web projects. Examples are in [SETUP.md](docs/SETUP.md). Existing Stripe and OCR settings stay private.
3. Set the supplier bootstrap administrator email/password locally. On a fresh GenPower database, set its management bootstrap administrator too. Bootstrap creates an administrator only when none exists.
4. Run `dotnet restore GenPower.sln` and `dotnet build GenPower.sln -m:1`.
5. In VS Code, open the repository root, select **GenPower + DieselFlow** in **Run and Debug**, and press **F5**. For one app, select **GenPower** or **DieselFlow**. In Visual Studio, select the **GenPower + DieselFlow** solution launch profile. You can also run `scripts/Start-Local.ps1 -App GenPower` and `scripts/Start-Local.ps1 -App DieselFlow` in separate terminals.

Stop running app instances before rebuilding to avoid Windows locking the output DLLs. Application data is not cleared by rebuilding.

## Supplier setup and daily work

The supplier administrator creates a warehouse, tank, incoming stock, employee accounts and a delivery truck. A Manager publishes a price. Direct customers can register and place orders; GenPower owners order from **Management → Diesel supply**, with no second supplier login.

Approval reserves available stock. A Manager schedules a truck and driver; the assigned warehouse records physical loading. The assigned driver progresses through In Transit, Arrived and Delivered, recording the actual quantity. Undelivered fuel remains on the truck until a warehouse employee records its return. Partial deliveries can be completed in further trips.

Each actual delivery creates one invoice, with the delivery fee charged once per order. GenPower owners can pay diesel invoices with hosted Stripe test checkout. DieselFlow reserves the balance and receives the verified result through RabbitMQ. Credits and eligible refunds retain the original invoice total. Price changes apply to new orders. PDF invoices and filtered PDF/Excel reports are available.

## Roles and integrations

DieselFlow has Admin, Manager, Warehouse Employee, Delivery Driver and Customer roles. Controllers and business services enforce permissions, ownership, warehouse scope and driver assignments. Employee deactivation and role changes invalidate sessions. Forms validate on both client and server and require antiforgery tokens.

The two businesses exchange events **only through RabbitMQ**. Each keeps its own database, transactional outbox, duplicate inbox keys, logs and dead-letter queue. Either app can operate while the other is offline. GenPower's resident/management coordination happens locally within its own host and database.

GenPower uses Stripe test checkout for resident invoices and diesel supply invoices. Direct DieselFlow invoices also support Stripe test checkout. Forecasting uses the Nixtla TimeGPT API when configured. When API access is unavailable, the forecast labels its local statistical estimate and shows when there is insufficient history.

See [setup](docs/SETUP.md), [migration](docs/MIGRATION.md), [message contracts](docs/MESSAGE-CATALOGUE.md), [architecture](docs/ARCHITECTURE.md) and [testing](docs/TESTING.md) and [verification results](docs/VERIFICATION.md). `docker compose up --build` provides a separate fresh demonstration environment after replacing `.env.example` values; it does not import an existing workstation database.

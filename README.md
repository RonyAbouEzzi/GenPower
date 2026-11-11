# GenPower — generator subscriptions in Lebanon

A university distributed web project with **two ASP.NET Core MVC applications, two separate MySQL databases, and RabbitMQ as the only communication path between applications**.

Residents use `GenPower.Client`. Staff use `GenPower.Admin`. Each app contains its own controllers, Razor views, view models, services, repositories, EF Core context, Identity accounts, message handlers, and SignalR hub. `GenPower.Contracts` contains eight immutable message contracts. `GenPower.Messaging` shares broker plumbing. `GenPower.Documents` provides the invoice presentation model and PDF renderer. These are class libraries; there are still exactly two deployed web apps.

## Open in Visual Studio

Open **GenPower.sln** with a Visual Studio version supporting .NET 10 and the **ASP.NET and web development** workload. Install the .NET 10 SDK, MySQL 8.0+, MySQL Workbench, and RabbitMQ with its matching Erlang version. Dependencies are pinned in the project files.

1. In **MySQL Workbench**, execute `database/client.sql` and `database/admin.sql`. These create `GenPowerClientDb` and `GenPowerAdminDb`; they do not drop existing data. Re-running them does not migrate existing columns: use an explicit ALTER script for subsequent schema changes.
2. Edit and execute `database/users.example.sql`, replacing the two passwords. Each app receives privileges only on its own database.
3. Start RabbitMQ. Enable its management plugin with `rabbitmq-plugins enable rabbitmq_management`. Create user `genpower`, set a password, and grant permissions on vhost `/` using the management UI. The apps declare their durable exchanges and queues automatically on connection.
4. In each application folder, copy `appsettings.Local.example.json` to **appsettings.Local.json**. Set the corresponding database password, RabbitMQ password, and one strong demonstration password. Keep `Demo:Enabled` true for the classroom demonstration. Local settings are ignored by source control and excluded from the delivery archive.
5. In Visual Studio 2026, select the shared **GenPower (Client + Admin)** launch profile supplied in `GenPower.slnLaunch`. If it is not selected automatically, choose **Configure Startup Projects → Multiple startup projects**, set both `GenPower.Client` and `GenPower.Admin` to **Start**, and use their `http` debug targets. Client opens on `http://localhost:5101`; Admin on `http://localhost:5102`.

Alternatively run `dotnet restore`, `dotnet build`, then run `scripts/Start-Local.ps1 -App Client` and `scripts/Start-Local.ps1 -App Admin` in two terminals.

### Demonstration accounts

All use the password you configure in `Demo:Password`; passwords are hashed by ASP.NET Core Identity. Accounts are created only when the environment is Development **and** demo data is enabled. Changing the configured password does not reset an existing account.

| App | Account | Role |
|---|---|---|
| Client | resident@genpower.test | Customer (Rami Haddad) |
| Client | fixed@genpower.test | Customer (Maya Khoury) |
| Admin | admin@genpower.test | All staff permissions |
| Admin | manager@genpower.test | Plans, generators, assignments, decisions, billing, reports |
| Admin | staff@genpower.test | Readings, invoices, reports |
| Admin | collector@genpower.test | Reading drafts and confirmation |

Residents start without subscriptions and choose their own first plan in **Client → My plan → Apply for a plan**. Select a generator covering your neighborhood, choose **Metered** or **Fixed monthly**, select one of that owner's active plans with its capacity and price, save a draft, then **Submit for approval**. In **Admin → Plan requests**, expand the compact review row and approve the resident's selected generator and plan. A metered plan also needs a unique meter number (for example `HAMRA-0001`) and starting reading (for example `1000`); a fixed plan needs no meter. Rejection returns the reason so the resident can choose again. Admin can still use **Subscribers → Assign subscription** directly when needed.

After approval, the resident receives the active subscription and decision through RabbitMQ. **My plan** shows the active subscription and request history. A resident can request a replacement, including switching Fixed/Metered, while keeping the current plan active until approval; request cancellation; or apply again after cancellation. Approval checks capacity and preserves invoice and meter history. Messages and decision reasons are optional. The demo plans use USD: 0.35 per kWh for metered billing and fixed monthly amounts of 50 or 90. See `docs/PLAN-REQUESTS.md` for the complete flow.

## Manager workspaces and locations

Admin sees everything. A Manager sees only their own generators and operations; Staff and Collector accounts belong to one Manager. Server-side authorization and ownership checks cover screens, mutations, photos, reports and live updates. Managers maintain their own neighborhood service areas; Admin must assign a Manager when creating one. Residents choose a covered generator and one of its owner's plans; approval rechecks coverage and capacity.

For an empty installation, create **Manager accounts → Service areas → Generators with owner and coverage → Owner plans → Team accounts**. Residents can then register and apply. Keep Demo disabled when testing a clean database. See `docs/MANAGERS-AND-AREAS.md` for setup, transfer/history rules and access boundaries.

## Database First workflow

SQL scripts are the source of truth. Existing installations must apply `database/migrations/20261108_initial_subscription_requests.sql`, `database/migrations/20261108_monthly_billing.sql`, `database/migrations/20261109_my_plan.sql`, `database/migrations/20261109_manager_areas.sql`, and `database/migrations/20261109_service_area_owners.sql` before starting both updated apps; fresh schemas already include this change. Back up existing installations before migrating or performing an explicitly requested fresh-test reset. The submitted EF Core entities and contexts were scaffolded from MySQL. **Scaffolding is already done; it is not required to run the project.** To regenerate after a schema change:

```powershell
$env:GENPOWER_SCAFFOLD_CONNECTION = 'Server=localhost;Database=GenPowerClientDb;User=YOUR_SCHEMA_READER;Password=YOUR_PASSWORD;SslMode=Preferred'
.\scripts\Scaffold.ps1 -App Client
```

Repeat with the Admin database and `-App Admin`. The script includes only the business tables, excludes Identity's tables from entity generation, restores the Identity context base class, and builds the result. Keep custom behavior outside `Models/Entities` and `Data/Generated`. Identity table mappings and optimistic concurrency configuration live in partial context files.

## External OCR API

Create an **Azure AI Vision** resource that supports Image Analysis Read. In Admin's local settings set `Ocr:Endpoint` to the resource's HTTPS endpoint and `Ocr:ApiKey` to its key.

Meter readings offer two separate entry paths:

- **Enter manually:** select the resident/meter, see the last confirmed kWh value, and type the new cumulative value. A photo is optional.
- **Read from photo:** upload a JPEG or PNG first. OCR matches the unique registered meter number and loads its assigned resident. The previous kWh value comes from the database; OCR suggests the new value. Review/correct the suggestion, save the draft, and explicitly confirm it. No resident-name search is required.

If a meter cannot be identified, the photo screen asks for its exact meter number or a clearer photo. It never guesses a resident. After confirmation, the resident's meter history receives the previous value, new value, and consumption through RabbitMQ. See `docs/METER-READINGS.md` for the complete flow and its checks.

If no credentials are configured or the API is unavailable, the screen clearly requests manual entry. Live Azure recognition has been verified with five real meter photos. Mechanical black and red digits are combined as a whole number (012366 → 12366 kWh), with focused enhancement for unclear digits and mandatory human review. No API key or private photo is bundled.

## Resident plan catalogue

The resident **Plans** page displays cards from generators covering their saved map location, with All, Metered, and Fixed monthly filters. Cards show capacity, rate, Maintenance, and the fixed monthly total. Choosing a card opens a review page instead of a plan dropdown. **My plan** retains the active subscription, cancellation, and request history. Drafts are submitted for approval; the existing plan stays active until a replacement is approved. See `docs/PLAN-REQUESTS.md`.

Plan owners can set **Plan image URL** when creating or editing a plan. The URL is stored in both apps through catalogue synchronization and displayed on cards, review, and My plan. Blank or broken links use local artwork. Existing installs apply `database/migrations/20261110_plan_images.sql` before starting the updated apps; this preserves existing data.

## Map locations and generator coverage

Managers add a pin and coverage radius in **Service areas**, then attach those circles to their generators. Admin must assign the coverage to a Manager. Residents place their own pin during registration or in **My profile**. **My plan** offers generators whose coverage contains that pin, with a separate approval and capacity check on Admin.

The resident's location and service address are locked while a request is under review or a plan is active. Contact details remain editable. An approved cancellation unlocks the location. Existing installations retain their data; no location is guessed from a neighborhood name. Map backgrounds need an internet connection. See `docs/MAP-COVERAGE.md` for setup, migration and verification.

## Billing rules

- Metered: `(current confirmed cumulative kWh − previous confirmed cumulative kWh) × price per kWh`, rounded once to two decimal places, plus the recorded Maintenance charge.
- Fixed: the agreed monthly amount plus Maintenance. No reading or meter is required.
- Amperage controls allocated generator capacity. A meter number is unique and belongs to one subscription, whose customer is unique. It cannot be shared.
- Applications and replacements can choose either billing option. The current plan stays active until Admin approves replacement or cancellation. Cancellation releases capacity once; reapplication preserves the connection identity, meter ownership and history. Approval activates the exact selected plan under generator locks.
- **Monthly billing:** choose the month, All/Fixed/Metered, and optionally one resident, then Generate invoices. All active fixed subscriptions and confirmed metered readings are eligible. Existing invoices and unconfirmed meters are skipped; rerun after confirming more readings to issue only missing invoices.
- **Current pricing:** edit energy prices and **Maintenance** whenever needed, including weekly. New invoices use the rates effective on their issue date, without prorating, including when billing an earlier month. Issued invoices retain their original charges. See `docs/MONTHLY-BILLING.md`.
- One reading per meter/month and one invoice per resident/month, enforced in both databases. Readings default to the current month in Beirut. The latest confirmed reading can be corrected with a reason and verification before invoicing; invoiced readings and older confirmed history remain protected.
- **Card payment:** Stripe-hosted test checkout accepts the published `4242 4242 4242 4242` test card. Configure the test secret in the ignored `appsettings.Stripe.local.json`; card details stay on Stripe. Verified callbacks, signed webhooks and background reconciliation record payments once and synchronize through RabbitMQ. See `docs/DEMO-PAYMENTS.md`.

## Tests and evidence

Run `dotnet test GenPower.sln`. Optional integration tests require an isolated database initialized with the submitted SQL:

```powershell
$env:GENPOWER_TEST_CLIENT_DB = 'Server=localhost;Database=GenPowerClientDb;User=genpower_client;Password=YOUR_PASSWORD;SslMode=Preferred'
$env:GENPOWER_TEST_ADMIN_DB = 'Server=localhost;Database=GenPowerAdminDb;User=genpower_admin;Password=YOUR_PASSWORD;SslMode=Preferred'
$env:GENPOWER_TEST_RABBIT_PASSWORD = 'YOUR_BROKER_PASSWORD'
$env:GENPOWER_TEST_RABBIT_PORT = '5672'
dotnet test GenPower.sln
```

Without these variables, integration tests are explicitly skipped. See `docs/VERIFICATION.md` for the actual validation performed, `docs/REQUIREMENTS.md` for the assignment mapping, and `docs/DEMO.md` for the 3–5 minute presentation.

## Optional Docker Compose demo

Copy `.env.example` to `.env`, choose passwords, then run `docker compose up --build`. This starts both apps, RabbitMQ, and one MySQL server containing the **two separate databases** with distinct users. Workbench can connect to `localhost:3307`; RabbitMQ Management is on `localhost:15672`. App ports remain 5101 and 5102. Named volumes preserve databases, broker messages, uploaded photos, and data-protection keys.

The Compose setup is for local demonstration. SQL initialization runs only on a fresh MySQL volume. Do not delete volumes to apply ordinary schema updates. Container execution was not available in the implementation environment; the native Windows/MySQL/RabbitMQ path is the tested setup.

## Documentation

- `docs/ARCHITECTURE.md`: boundaries, folders, reliability, and diagrams.
- `docs/MESSAGE-CATALOGUE.md`: all eight messages and their queues.
- `docs/REQUIREMENTS.md`: assignment traceability.
- `docs/DEMO.md`: presentation and code explanation guide.
- `docs/VERIFICATION.md`: results and remaining external setup.
- `docs/UI-DESIGN.md`: supplied color palette, light/dark themes, responsive behavior, and redesign verification.
- `docs/METER-READINGS.md`: photo-first meter identification and optional-photo manual entry.
- `docs/PLAN-REQUESTS.md`: resident plan selection, initial approval, and later changes.
- `docs/MONTHLY-BILLING.md`: batch generation, monthly pricing, and safe reading corrections.

- `docs/MAP-COVERAGE.md`: map pins, coverage radii, geographic eligibility and location locking.

- `docs/AUTHORIZATION-AND-VALIDATION.md`: role boundaries, ownership checks, validation and friendly errors.

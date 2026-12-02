# Setup

## Private settings

Create `src/GenPower/appsettings.Local.json` for GenPower and `src/DieselFlow/appsettings.Local.json` for DieselFlow. These files, `.env`, `.local`, App_Data and runtime logs are ignored by Git. Never place credentials in shared settings or source control.

GenPower example (replace placeholders locally):

```json
{
  "ConnectionStrings": { "DefaultConnection": "Server=localhost;Port=3306;Database=GenPowerDb;User=genpower_app;Password=YOUR_PRIVATE_PASSWORD;SslMode=Preferred" },
  "RabbitMQ": { "HostName": "localhost", "Port": 5672, "UserName": "genpower", "Password": "YOUR_PRIVATE_BROKER_PASSWORD" },
  "Bootstrap": { "ManagementAdminEmail": "YOUR_ADMIN_EMAIL", "ManagementAdminPassword": "YOUR_PRIVATE_INITIAL_PASSWORD" },
  "Demo": { "Enabled": false },
  "Ocr": { "Endpoint": "YOUR_AZURE_ENDPOINT", "ApiKey": "YOUR_PRIVATE_AZURE_KEY" }
}
```

For an existing installation, preserve its private settings and Stripe file; only change the connection database to `GenPowerDb` and move management OCR settings into the combined host. Keep photos from the old management App_Data folder. Existing accounts need no bootstrap replacement.

DieselFlow example:

```json
{
  "ConnectionStrings": { "DefaultConnection": "Server=localhost;Port=3306;Database=DieselSupplyDb;User=diesel_app;Password=YOUR_PRIVATE_PASSWORD;SslMode=Preferred" },
  "RabbitMQ": { "HostName": "localhost", "Port": 5672, "UserName": "genpower", "Password": "YOUR_PRIVATE_BROKER_PASSWORD" },
  "Bootstrap": { "AdminEmail": "YOUR_SUPPLIER_ADMIN_EMAIL", "AdminPassword": "YOUR_PRIVATE_INITIAL_PASSWORD" },
  "Forecast": { "ApiKey": "" },
  "Database": { "Initialize": false }
}
```

Administrator passwords need at least ten characters with uppercase, lowercase, a number and a symbol. Bootstrap runs only while no administrator exists. Remove initial bootstrap password values after setup if you prefer. Employee passwords are set by the supplier administrator; direct customers register at `/Account/Register`.

Use your existing workstation MySQL root connection for local development if that is already configured. For a shared deployment, use the separate application database users from `database/users.example.sql`. Applications have no permissions on the other business's database. Enable HTTPS for deployment and retain separate persistent App_Data/key directories for the two web applications.

## First supplier run

1. Run the two fresh schema scripts in Workbench, or migrate the existing GenPower records first.
2. Start RabbitMQ and both web projects. GenPower is port 5101; DieselFlow is port 5102. The old management URL is now `http://localhost:5101/Management`.
3. Sign in to DieselFlow using the local supplier bootstrap account.
4. Create a warehouse and tank; record incoming diesel with its purchase cost.
5. Create a Manager, assigned Warehouse Employee and Driver under Team accounts; add a delivery truck.
6. Publish the price, delivery fee and optional USD/LBP exchange rate under Pricing. GenPower receives the catalogue asynchronously.
7. Place a direct customer order or use GenPower → Diesel supply. Approve/reserve, schedule, load, deliver, invoice and record payment.

Publish a new price from Pricing whenever required. Order rates remain unchanged. For partial deliveries, record physical return of unreceived fuel before scheduling that portion again. A loaded/in-transit cancellation is declined until the stock is accounted for.

## Forecast API

The `Forecast:ApiKey` setting belongs to your own Nixtla TimeGPT account. The adapter sends only aggregate monthly delivered-litre totals to `POST https://api.nixtla.io/v2/forecast` with bearer authentication, `freq=MS`, a single series and a four-month horizon (the current month and the next three). It does not send customer names, addresses or account records. The request follows the [official Nixtla OpenAPI specification](https://github.com/Nixtla/nixtla/blob/main/timegpt-docs/openapi.json).

At least six complete months of sales are needed. Before that, the screen explains the missing history. Without a key or when the service fails, the report explicitly identifies a local moving-average/trend estimate. Open **Demand forecast** from the operator dashboard. For each of the next three months, DieselFlow shows the estimated demand and compares it with today’s unreserved stock. The comparisons are independent and do not account for future stock movements or incoming deliveries. **Try demo data** runs the same planner with six sample monthly totals and 1,200 L of sample stock without changing any database records.

## AI assistant

Create a key in [OpenRouter](https://openrouter.ai/settings/keys) and set the `Assistant__ApiKey` environment variable on the DieselFlow server. The default model is `google/gemma-4-26b-a4b-it:free`. Set `Assistant__Model` to use another compatible OpenRouter model.

Admins and managers can open **AI assistant** from the sidebar. Greetings, direct order lookups and the suggested questions work without OpenRouter. For other wording, OpenRouter writes conversational replies and recognizes operational questions. The default setup tries the free Gemma and Liquid models, then uses OpenRouter’s Free Models Router if neither returns a usable result. DieselFlow retrieves operational data locally and sends no order records or customer details from the database to OpenRouter. Forecast questions use the normal TimeGPT configuration. The assistant has no write actions.

## Containers

Replace every value in `.env.example`, save it privately as `.env`, and run `docker compose up --build`. Compose initializes two databases and separate restricted app users on its own MySQL volume, plus RabbitMQ and the two web hosts. It starts a fresh supplier business and a fresh GenPower business; it does not reset or import your regular MySQL server. Existing Compose volumes retain their data and do not rerun initialization scripts. Use the migration guide for an existing installation.

## EF migrations and Workbench

GenPower's preserved business tables remain schema-first. `FuelDbContext` and `DieselDbContext` include EF migrations and model snapshots. Their Workbench scripts include matching migration history markers. Future changes can be generated with `dotnet ef migrations add` using the design-time factories; use the appropriate project and context, review the migration, and apply it with a maintenance connection. Runtime application users do not need schema-altering privileges.

# Database First
Run client.sql and admin.sql in MySQL Workbench using a schema administrator. Both include their own ASP.NET Core Identity schema, business tables, constraints, Outbox and message logs. The portable setup uses a separate restricted account for each app. The user's local Workbench setup uses the existing root account on port 3306; each app still accesses only its own configured database. The applications do not create, migrate, or share databases at runtime.

The checked-in business models and contexts are generated from these scripts using EF Core reverse engineering. See scripts/Scaffold.ps1 to regenerate them. Custom Identity configuration is kept in partial context files. SQL scripts remain the source of truth.


## Existing installation: initial subscription requests

Apply `migrations/20261108_initial_subscription_requests.sql` before starting both updated applications. It makes `plan_change_requests.SubscriptionId` nullable in both databases. NULL denotes a first-plan request before any subscription exists; existing plan changes retain their subscription IDs. The change preserves existing data and can be applied again without deleting rows. Fresh `client.sql` and `admin.sql` already define these columns as nullable.

The local Visual Studio project has already had this update applied, with a backup under `.local/backups`. No SQL needs to be rerun there. Restart both applications to load the updated code and shared contract.


## Existing installation: monthly billing

Apply `migrations/20261108_monthly_billing.sql` once. It adds Admin's plan/month pricing table and unique resident/month invoice keys in both databases. The script preserves invoice amounts and recovers a monthly price only from unambiguous matching historical invoice snapshots. Check for duplicate resident/month data before adding the indexes; do not delete financial records to force an upgrade. Fresh schema scripts already contain these definitions. The table is included in `tables.json` for later EF Core reverse engineering.


## Existing installation: My plan and checkout

Apply `migrations/20261109_my_plan.sql` once before restarting both updated apps. It adds Subscribe/Change/Cancel request actions in both schemas, classifies old initial applications, and saves each existing invoice's generator reference. Back up first and verify no invoice references a missing subscription before backfilling the generator. Existing amounts, payment records, readings, meters and subscriptions are preserved.


## Existing installation: plan image URLs

Back up both databases and stop both applications, then run `migrations/20261110_plan_images.sql` with a schema administrator. It adds nullable `ImageUrl varchar(2048)` fields to Admin's `plans` and Client's `plan_copies`. It checks for existing columns and is safe to rerun. No existing rows, Identity accounts, rates, invoice amounts, subscriptions, or readings are rewritten. Fresh `admin.sql` and `client.sql` already contain the fields.

Deploy both updated applications together. Editing a plan's optional HTTPS image URL publishes it through the existing catalogue message; browser-loaded images use local fallbacks. SQL scripts remain the source of truth for later EF Core reverse engineering.

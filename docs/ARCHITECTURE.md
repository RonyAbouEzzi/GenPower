# Architecture and folder guide

![GenPower architecture](architecture.png)

```text
Resident browser                           Staff browser
      | HTTPS + own SignalR hub                  | HTTPS + own SignalR hub
      v                                         v
GenPower.Client                            GenPower.Admin
  Controllers -> Services -> Repositories     Controllers -> Services -> Repositories
                      |                                           |
              ClientDbContext (EF Core)                    AdminDbContext (EF Core)
                      |                                           |
              GenPowerClientDb                            GenPowerAdminDb
              own Identity users                          own Identity users
              local snapshots                             authoritative billing
              Outbox + ProcessedMessages                  Outbox + ProcessedMessages
                      |                                           |
              OutboxDispatcher ----> RabbitMQ <---- OutboxDispatcher
              InboxConsumer    <----          ----> InboxConsumer
                                           
                            Admin -> Azure AI Vision (meter-photo OCR)
                            Client -> Stripe-hosted test Checkout + signed webhooks

Both applications reference GenPower.Contracts, GenPower.Messaging and GenPower.Documents.
Neither application connects to the other's database or calls its HTTP endpoints.
```

## Projects

| Project | Responsibility |
|---|---|
| GenPower.Client | Resident MVC application and its database ownership |
| GenPower.Admin | Staff MVC application, authoritative operations, OCR, reporting |
| GenPower.Contracts | Immutable wire records, envelope, schema version, routing keys |
| GenPower.Messaging | Broker connection, topology, hosted inbox/outbox workers, storage interfaces |
| GenPower.Documents | Invoice presentation data, embedded fonts and server-side PDF rendering; no database or message transport |
| GenPower.Tests | Business rules, contracts, OCR/export, optional real MySQL/RabbitMQ tests |

The shared class libraries and test project are not extra deployed applications.

## Inside each web project

| Folder | What belongs here |
|---|---|
| Controllers | Authentication/authorization, bind input, call services, select view/redirect |
| Views | Razor presentation grouped by controller, shared layout and validation partial |
| ViewModels | Validated form input and page-specific presentation models |
| Models/Entities | Database-first EF entities; regenerate instead of editing manually |
| Models/ApplicationUser.cs | Application's Identity user type |
| Services | Workflow rules, transaction boundaries, ownership, billing decisions |
| Repositories | Local EF queries and persistence operations, including locking queries |
| Data/Generated | Scaffolded context |
| Data | Identity/concurrency partial configuration and development bootstrap |
| Messaging | App-specific handlers, transactional inbox store, outbox writer, snapshots |
| Integrations | External OCR and Stripe test Checkout behind interfaces |
| Hubs | Authenticated SignalR connections to this app only |
| Infrastructure | Dependency health checks |
| Reporting (Admin) | Report data and Excel document generation |
| wwwroot | Local CSS, browser behavior, vendored JavaScript libraries |
| App_Data | Runtime private photos and data-protection keys; excluded from source delivery |

Controllers do not execute SQL or calculate invoices. Services coordinate workflows and use local repositories/context for one database transaction. Repositories do not contact the other application. View models prevent accidental binding of ownership, prices, paid status, or capacity counters from a submitted form.

## Data ownership

Client owns registration, customer profile edits, initial subscription and plan-change drafts/submissions, and payment attempts. Admin receives profile/request/payment messages and stores its own records. Admin owns generators, plans, assignments, unique meters, approved decisions, confirmed readings, immutable invoice pricing snapshots, and the payment ledger. Client receives copies for its signed-in customer.

Every app has its own Identity schema and cookies. A Customer account does not grant staff access. Runtime MySQL users have access only to their own schema. Cross-application references are IDs in messages, never cross-database foreign keys.

## Resident plan selection and approval

An unassigned resident chooses Fixed or Metered and an active plan from Client's synchronized catalogue. Client saves an editable draft without requiring a subscription ID. Submission adds the existing `PlanChangeRequested` event to its local Outbox; a null `SubscriptionId` identifies a new subscription request. An existing subscription ID identifies a later capacity change. A unique active-submission key permits one submitted request per resident.

Admin reviews the selected plan and approves or rejects it. Initial approval supplies the generator and, only for Metered, a unique meter number and starting reading. The service obtains the plan from the stored request, so staff cannot silently substitute a different plan through posted fields. It locks the generator and customer, validates availability and capacity, creates the subscription/meter, records the decision, and queues `SubscriptionUpdated` and `PlanChangeDecided` in one local transaction. Rejection records a reason without creating a subscription. Client receives both results through RabbitMQ and updates its own database and UI. Admin's direct assignment path remains available and uses the same assignment rules.

This uses the same two applications, two databases, eight message types, and existing request tables. See `PLAN-REQUESTS.md` for the user steps.

## Reliable message processing

1. A service saves the business change and its outbox row in the **same local transaction**.
2. `OutboxDispatcher` sends persistent messages with mandatory routing and publisher confirms. It marks a row published only after broker confirmation. Failed publication leaves the row pending for another attempt.
3. `InboxConsumer` uses manual acknowledgment and prefetch 1. It checks the envelope/type/direction, opens a fresh scope, and asks the local message store to process it.
4. The store inserts a unique `processed_messages` key and applies the handler in one local transaction. An existing key records a duplicate and returns without applying the change again. Versioned snapshots ignore stale updates.
5. The consumer acknowledges only after successful persistence. Transient errors retry after 1, 5, and 15 seconds, for four total attempts. Invalid messages go directly to the failure route. Exhausted failures are published with confirms to the app's DLQ before the original delivery is acknowledged.
6. After a commit, the app notifies its own SignalR clients. Resident notifications use groups named by authenticated customer ID. Notifications contain a change type; the browser fetches authorized page data from its own app. Reconnection refreshes the local page data.

This is **at-least-once transport with idempotent business handling**, not exactly-once delivery. An outbox worker crash after broker acceptance can cause a duplicate; the receiver safely ignores it. DLQ transfer can also be duplicated after a crash. Keep the original message ID when replaying a repaired message.

The baseline deploys one instance of each web app. Multiple dispatcher instances could publish duplicates; inbox keys still protect effects, but ordered high-throughput multi-instance operation would require outbox claiming/partitioning. This is outside the classroom scope.

## Capacity, meters, billing, and payments

Assignments and approvals lock the generator row, then validate capacity inside a transaction. A unique meter-number index and a unique meter-to-subscription index enforce exclusivity. Customer-to-subscription uniqueness enforces one connection per customer in this project. Cancellation changes its status and releases capacity; reapplication reuses the connection identity. Invoice generator IDs are immutable snapshots, preserving report grouping across later generator changes.

Admin owns month-specific plan prices keyed by plan and billing month. Generation prepares defaults for the month, then commits one eligible invoice and its existing InvoiceUpdated message per local transaction. Plan, subscription, meter, and confirmed-reading locks protect billing against concurrent generation and corrections. Resident/month unique keys in both schemas are the final duplicate guard. Batch reruns skip existing invoices and unconfirmed meters. Price edits do not update invoice snapshots or report totals. See `MONTHLY-BILLING.md`.

Readings remain drafts until a person confirms them. Confirmation locks the meter, checks cumulative and month ordering, saves the previous reading, advances the meter, and queues the confirmed snapshot atomically. Invoicing locks the subscription, checks its unique monthly invoice, and stores all inputs used in the calculation. Later plan price changes do not alter issued invoices.

My plan displays the active connection with application, replacement and cancellation actions. Both resident messages and staff decision reasons are optional. Cancellation requires Admin approval, while pending replacements leave the existing plan active. The existing request message carries the action; approved status changes use the existing subscription snapshot.

Client computes payment amount from its own invoice snapshot, not a posted amount. A stable attempt ID, invoice row lock and unique successful invoice key prevent duplicate success. Receipts distinguish saved payment from billing confirmation and prevent starting a second successful checkout while confirmation is pending. Admin validates the customer, invoice, amount, currency, and outcome before adding a unique transaction to its ledger and publishing the paid invoice snapshot.

## Operational boundaries

The provided UI uses USD demo pricing. Local timestamps in message/audit logs are displayed as UTC; report payment-month boundaries use Asia/Beirut. The monthly period is explicit and confirmed by staff. Reporting shows billed amounts by invoice period, collected amounts by payment date, outstanding on those invoices, and current capacity. These measures are intentionally labeled separately.

For a public deployment, configure HTTPS, production secrets, encrypted/backed-up data-protection keys, database/broker backups, retention for logs/photos, and staff provisioning. The supplied startup accounts and Compose settings are for local academic demonstration.


## Manager ownership and public service areas

`Security/ManagerScope.cs` supplies the authenticated manager scope and Identity claims factory. `Data/AdminDbContext.Scope.cs` applies owner query filters and mutation guards independently of controllers. `Services/OwnershipRules.cs` checks owner/coverage eligibility; `AreasController` and `AreaService` let Admin and Managers maintain owner-scoped neighborhoods. Admin must assign a valid Manager; generators can use only their owner's active areas. Staff/Collector creation binds accounts to their Manager. `Models/Entities/ManagerOwned.cs` retains the ownership interface outside scaffolded entity files.

Areas and generator coverage are authoritative in Admin and replicated as public catalogue copies in Client through PlanCatalogueUpdated. Each owner has their own plan catalogue; residents select a covered generator and its owner's plan. Subscription, invoice, request and reading ownership is stored explicitly. Historical invoice/reading owner/name snapshots survive a later transfer of the live subscription. Meter numbers are a global registry; meter operations require an authorized subscription or reading before accessing that registry. This intentionally avoids filtering away old reading history when a subscription moves owners.

The background message handlers use a trusted system context; every authenticated HTTP request has a fail-closed scope unless it is Admin. Admin SignalR notifications use the admins group; teams use manager:{ManagerId}. The Client hub remains resident-specific. No public catalogue snapshot contains resident profiles, invoices or payments.


## Card checkout and Maintenance update

Stripe's official .NET SDK creates test-only hosted sessions. Client persists one active checkout per invoice, uses its server-generated ID as Stripe's idempotency key, verifies provider metadata/amount/status and saves one PaymentAttempt plus one outbox result in a transaction. Authenticated return handling, signed webhook processing and background reconciliation share that idempotent path. Card details never enter either app. The original eight routed messages remain unchanged in count; the existing catalogue, subscription and invoice DTOs gained an optional Maintenance value. Current issue-date pricing replaces the previous monthly-default freeze behavior. Both fixed and metered invoice snapshots store Maintenance separately.

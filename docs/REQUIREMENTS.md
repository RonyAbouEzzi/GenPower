# Assignment traceability — Option 1

Source: *Advanced Programming — Project, Academic year 2026–2027*, supplied university PDF. The handout calls the numbered items “Suggested Features (for Grading and Evaluation)”; this implementation treats all 13 as its target checklist. A final grade also depends heavily on the student's understanding and presentation.

| # | Assignment item | Implementation / demonstration |
|---|---|---|
| 1 | Authentication and authorization | Separate Identity stores, cookie names and staff/customer roles; ownership checks on resident records; role restrictions on staff actions |
| 2 | CRUD in both apps | Client initial-plan and capacity-change draft create/read/update/delete, resident billing-option selection, submission and approval, plus profile editing; Admin generator/plan CRUD, monthly plan prices, filtered batch invoicing, reading draft CRUD and protected confirmed corrections; submitted/financial records are protected from deletion |
| 3 | EF Core and separate databases | MySql.EntityFrameworkCore, two scaffolded contexts, two Workbench SQL scripts, independent runtime users |
| 4 | MVC and layered architecture | Per-app Models, Views, Controllers, ViewModels, Services and Repositories; interfaces and dependency injection |
| 5 | RabbitMQ | Topic exchange, two durable inbox queues, routing keys, publisher confirms |
| 6 | Shared contracts, at least four | Eight shared contracts covering both directions, versioned JSON envelope |
| 7 | Reliability | Manual acknowledgment, bounded retries, two DLQs, transactional inbox idempotency, snapshot versions |
| 8 | Background consumers | InboxConsumer and OutboxDispatcher hosted inside each app |
| 9 | SignalR | Authenticated hubs, customer groups, in-page updates after message commits, reconnect handling |
| 10 | Reports and export | Filtered Chart.js bar chart, monthly statistics, generator summary table, real .xlsx export using the same report result |
| 11 | Validation, errors, logging | Data annotations, unobtrusive browser validation, service rules, database constraints, anti-forgery protection, message logs, audit logs, friendly validation errors |
| 12 | External AI/advanced API | Azure AI Vision Image Analysis Read adapter; separate photo-first meter-number identification and optional-photo manual entry; previous/new kWh preview, suggested reading/confidence, required human verification; live Azure recognition verified on five photos; deployers configure their own credentials |
| 13 | Online payment and result message | Stripe-hosted test-card checkout, server-verified results, signed webhooks and recovery, amount/owner checks, private receipts, duplicate-payment protection, result event, Admin ledger and paid-invoice return event |

## Submission artifacts

| Required artifact | Included location |
|---|---|
| Complete Visual Studio solution | GenPower.sln |
| Both applications and shared contracts | src/ |
| Database scripts or migrations | database/client.sql, database/admin.sql, database/migrations/20261108_initial_subscription_requests.sql, database/migrations/20261108_monthly_billing.sql |
| RabbitMQ instructions or Compose | README.md, compose.yml |
| Features and architecture diagram | README.md, docs/ARCHITECTURE.md, docs/architecture.png |
| Message catalogue | docs/MESSAGE-CATALOGUE.md |
| Screenshots | docs/screenshots/ |
| 3–5 minute demo preparation | docs/DEMO.md |

Optional additions are the transactional Outbox, health endpoints, automated tests, and Compose configuration. The tested native setup and any unverified external/runtime dependencies are listed in `VERIFICATION.md`. The Docker bonus should only be claimed as demonstrated after running it on a Docker-enabled machine.

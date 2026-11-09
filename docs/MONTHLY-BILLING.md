# Billing, current prices and Maintenance

Choose a billing month and All/Fixed/Metered or one resident, then **Generate invoices**. Active fixed subscriptions and confirmed metered readings are eligible. Unconfirmed meters and existing resident/month invoices are skipped. Running it again after entering more readings generates only missing invoices. Database unique keys protect against duplicate resident/month invoices, including across owner transfers.

## Issue-date pricing

The user explicitly selected **the rate effective on the invoice date, with no prorating**. Change a plan's energy price and Maintenance whenever needed, including weekly, in **Plan catalogue** or **Billing → Invoice pricing**. Those are current prices for all future issues, including late invoices for earlier billing months. This supersedes the previous freeze-on-first-generation monthly-default behavior. The monthly pricing rows remain implementation/history storage; they do not override the current plan at issuance.

Fixed total = current fixed monthly amount + Maintenance. Metered total = confirmed consumption × current kWh price + Maintenance. Maintenance is a separate flat charge added once per invoice. No weekly split or consumption split is estimated. Issued invoices preserve their unit/fixed amount, Maintenance, total and issue date; editing prices never recalculates issued invoices, resident copies, reports or payments. Plan and pricing concurrency checks reject stale edits.

## Readings and capacity

The reading list defaults to the current Beirut month and supports month/status filtering. Drafts can be reviewed/edited. The latest confirmed reading can be corrected with explicit verification and a reason before invoicing. Older or invoiced readings remain protected. Existing meter numbers stay globally unique.

Initial activation, replacement and direct assignment recheck generator ownership, map coverage and amperage under locks. An allocation over capacity cannot be approved; capacity cannot be reduced below current allocations. Cancellation releases allocation once while keeping invoice history.

## Migration

Apply `database/migrations/20261109_stripe_maintenance.sql` once, with both apps stopped, after the earlier migrations. It adds fee snapshots, plan concurrency versions and Client checkout storage. Existing issued totals are untouched and historical Maintenance starts at zero. Fresh schema scripts already contain these fields. The data-preserving updater backs up both schemas and files. The local installation has its own private configuration; no database reset is part of this update.

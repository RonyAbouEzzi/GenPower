# Monthly billing and reading corrections

## Generate invoices

1. Open **Admin → Billing**. The current month in Beirut is selected automatically.
2. Choose the billing month, **All**, **Fixed**, or **Metered**, and optionally one resident. Apply filters to inspect the list; Generate invoices uses the currently selected controls even if filters have just changed.
3. Set the month's plan prices through **Monthly prices**. Each plan has its own price for each month. Catalogue prices are defaults for a month that has not been prepared. On first generation the defaults are saved for all plans, including meters that still lack readings.
4. Press **Generate invoices**. Active fixed subscriptions do not need readings. Metered subscriptions need a confirmed reading for the selected month. The result reports generated invoices, already issued invoices, meters awaiting confirmation, and inactive connections skipped.
5. Enter and confirm the remaining meter readings, then generate again for the same month. Only missing invoices are created.

Generation commits each invoice with its outgoing snapshot in its own transaction. An interrupted run may already have issued some invoices; repeating it completes the rest safely. Concurrent clicks cannot create duplicate resident/month invoices. A unique key enforces this in both Admin invoices and Client invoice copies, in addition to subscription locking and service checks.

## Prices and historical amounts

Monthly prices are kept in Admin's `plan_monthly_prices` table, keyed by plan and month. Admin and Manager can edit them; Staff can generate invoices. A monthly price change applies to invoices generated afterward for that month. Issued invoices retain their own price, previous/new readings, consumption, fixed amount, total, and currency. Reports aggregate these stored invoice amounts, and payment calculation uses the issued invoice total.

Updating a catalogue price changes starting defaults for an unprepared month. It does not replace a month's saved rate. For example, a November meter reading confirmed late still uses November's saved rate after the December price has changed. If the November rate itself is corrected, new November invoices use the correction and previously issued invoices keep their saved amounts.

## Filter and edit readings

**Meter readings** opens with the current billing month. Choose another month and Apply month to inspect that period; status chips filter its drafts and confirmed readings. The table includes resident names and meter numbers, with an explicit Edit action for eligible records.

Drafts can be edited before confirmation. The latest confirmed reading can also be corrected before its invoice is issued: its resident, month and photo remain fixed, its value cannot fall below the original previous reading, and the correction requires a reason and explicit verification. The change updates the meter, records an audit entry, and sends a higher-version reading snapshot to the resident. A stale edit cannot overwrite a newer correction.

Once invoiced, that reading cannot be edited. An older confirmed reading followed by a later confirmation is also protected, so corrections cannot invalidate later consumption history. Invoice generation and corrections lock the same subscription and meter; generation reads the current confirmed row after obtaining those locks.

## Generator amperage

Initial assignments and approvals reserve generator capacity under a database lock. Existing-subscription upgrades check the additional amperage under the same generator lock. An initial approval exceeding the limit stays pending with an error; an impossible upgrade is rejected. Generators with insufficient remaining capacity are disabled in the initial approval selector. A generator's capacity cannot be reduced below its current allocation. The database also enforces allocated amperage between zero and capacity.

## Existing installations

Back up both schemas and apply `database/migrations/20261108_monthly_billing.sql` once before starting the updated apps. It creates Admin's monthly-price table and adds resident/month unique invoice indexes in both databases. It can seed an unambiguous existing rate from matching invoice snapshots; it never rewrites issued invoice amounts. Fresh database scripts already contain the table and indexes. The local Visual Studio installation is updated by the delivery workflow; no manual SQL is needed there.

The system still consists of two MVC applications, two databases, and eight message types. The existing InvoiceUpdated and MeterReadingPosted messages carry the preserved invoice snapshots and reading corrections.

# Testing

Build before running checks: `dotnet build GenPower.sln -m:1`.

## Automated .NET tests

`dotnet test GenPower.sln --no-build --no-restore -m:1` runs the GenPower regression suite and DieselFlow business, forecasting and document tests. Tests needing MySQL/RabbitMQ are explicitly skipped unless their test environment variables are present. A skipped integration test is not evidence of a verified database or broker workflow.

For the existing GenPower integration tests, point `GENPOWER_TEST_ADMIN_DB` and `GENPOWER_TEST_CLIENT_DB` at the **same isolated GenPowerDb** initialized with the combined schema. Set `GENPOWER_TEST_RABBIT_PASSWORD`, `GENPOWER_TEST_RABBIT_PORT` and `GENPOWER_TEST_RABBIT_VHOST` for an isolated broker virtual host. Never point the tests at the live user database.

## Complete Windows system check

The repeatable `tests/run-platform-checks.py` creates its own temporary MySQL data directory/server on port 33416, fresh legacy/current databases, and a unique RabbitMQ virtual host. It refuses to use already occupied test ports. It creates no real purchases and uses named test-only accounts and simulated payments. Results and temporary private state are under the ignored TestResults directory. It stops its two test web hosts and MySQL process and removes its own RabbitMQ virtual host on completion.

Requirements: Python 3 with `websocket-client`, installed MySQL 8 server/client tools, and a running test RabbitMQ broker with management API and a `genpower` user allowed to create test virtual hosts.

Set these private environment variables locally:

- `PLATFORM_TEST_RABBIT_PASSWORD`: test broker password.
- `PLATFORM_TEST_RABBIT_PORT`: default 5672.
- `PLATFORM_TEST_RABBIT_MANAGEMENT_URL`: default `http://127.0.0.1:15672`.
- `PLATFORM_TEST_MYSQL_BIN`: optional path to MySQL's bin directory (defaults to the standard MySQL 8 Windows installation).

Then run `python tests/run-platform-checks.py`. The isolated apps use ports 5117 and 5118. It runs all .NET tests with real test database/broker settings, then HTTP and message checks for:

- Preserving both old accounts and password hashes, duplicate emails across portals, and safe repeat migration.
- Replaying old broker-confirmed events missing from imported inbox keys.
- Separate resident/management cookies and preserved GenPower plan approval, location locking and invoice downloads.
- All supplier roles, warehouse ownership, driver assignments, session invalidation and antiforgery.
- Offline supplier ordering, duplicate delivery, versioned responses and order-specific contact snapshots.
- Reservations, concurrent approvals, insufficient stock, loading, partial delivery, physical returns and failed trips.
- Truck capacity, schedule conflicts, eligible and in-transit cancellation, receipt acknowledgment and original-rate snapshots.
- Pending payment confirmation, partial/cash settlement, credits/refunds and immutable invoices.
- Scoped SignalR messages, malformed input, bounded retries, rollback and dead-letter auditing.
- Every report query, PDF invoices, PDF/Excel exports and role-specific page rendering.

Set `PLATFORM_TEST_HOLD=1` only when you want to keep the isolated preview open after success. Create the `stop` file in the run's TestResults folder to close it cleanly. Test credentials and connection strings are written only into its ignored temporary state file; they are not production configuration.

## Visual review

Review the dashboard, mobile menu, inventory and invoice details at desktop and phone widths. Confirm tables scroll inside their panels and that invoice totals remain visible. Render exported PDFs and inspect the pages for clipping, alignment and readable Arabic/English text. Also open the exported Excel workbook and compare its totals with the same filtered report on screen.

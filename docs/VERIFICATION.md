# Verification record

Verified on 16 November 2026 with .NET 10, MySQL 8 and RabbitMQ on Windows.

| Check | Result |
| --- | --- |
| Solution build | Passed, zero warnings and zero errors |
| GenPower regression tests | 108 passed, none skipped |
| DieselFlow tests | 25 passed, none skipped |
| Isolated HTTP/database/RabbitMQ system checks | 125 passed |
| Publish Genpower.clientapp | Passed |
| Publish diesel.adminapp | Passed |
| Configured local installation smoke checks | 13 passed |

The system runner checks actual TRX test counters; a successful build or an empty test invocation is not counted as a test pass. See [TESTING.md](TESTING.md) to repeat the isolated suite. Generated logs, TRX files, temporary database files and fixture credentials stay in the ignored TestResults directory.

The system checks cover preserved legacy accounts and password hashes, repeatable migration, local resident/management synchronization, plan submission/approval, location locking, invoice PDFs, role and ownership restrictions, session revocation, inventory reservation races, loading and partial deliveries, physical returns, truck and scheduling limits, original price snapshots, payment/refund accounting, broker outages, duplicates, bounded retries and dead-letter auditing. They also exercise every report query and the PDF/Excel export endpoints.

Desktop and phone layouts were reviewed in a browser, including navigation, dashboard, stock and invoices. Exported invoice and report PDFs were rendered and visually checked for readable totals and clipping. These visual checks were manual, not screenshot regression tests.

The configured installation was started against a separate non-destructive copy of the existing GenPower data. Both old identity stores remain intact. Supplier bootstrap sign-in and empty initial business tables were checked. Stripe settings were compared byte for byte, and private Azure OCR settings were confirmed present. These smoke checks made no new external payment, OCR or forecasting request. The forecast adapter has automated response/failure tests; a live TimeGPT account/key is an optional deployment setting.

Private settings, data-protection keys, uploaded photos, local credentials and workstation service launchers are excluded from Git and publish output. Original databases are retained; migration and backup instructions are in [MIGRATION.md](MIGRATION.md).

Containers are provided as a deployment option. The verification above used native Windows services; a Docker image build was not executed in this environment.

The full 133-test and 125-system-check suites were repeated after consolidating the code into `Genpower.clientapp` and `diesel.adminapp`. Both renamed projects also passed publish and configured local startup checks. Each now directly compiles its MVC and business code, with one project file and one startup file.

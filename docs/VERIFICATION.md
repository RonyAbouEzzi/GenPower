# Verification record

## URL-backed plan images — 10 November 2026

105 .NET tests passed with real MySQL/RabbitMQ, none skipped. The image URL editor, validation, storage, catalogue delivery, resident cards/review/current plan, archived-plan artwork, clearing images, and historical invoice preservation were exercised through the actual MVC applications. The nullable-column migration was rehearsed twice on previous schemas without changing existing plan values. JavaScript checks verified failed-image fallback, bounded retries, previewing valid URLs, clearing images, and default artwork changes. No browser screenshot or successful retrieval from an external image host is claimed. See `evidence/plan-images-http.json` and `evidence/plan-images-tests.json`.


## Resident plan catalogue — 10 November 2026

87 .NET tests passed with real MySQL/RabbitMQ, none skipped. The new Plans page, billing filters, location coverage, Maintenance, fixed totals, preselected review, owned draft editing, pending/current states, forged URL/form rejection, and approved replacement delivery were checked through the actual MVC apps. Existing active plans remain on My plan. See `evidence/plan-catalogue-http.json` and `evidence/plan-catalogue-tests.json`. The browser preview host was unavailable; no new visual screenshot is claimed.


## Mechanical meter OCR update — 9 November 2026

**79 .NET tests passed, none skipped**, including real MySQL/RabbitMQ integration. Debug and Release builds completed with zero warnings and errors. All five supplied real photos were processed through Azure; all six complete counters matched their expected whole-number readings. The first counter is 012366 → 12366 kWh.

The actual MVC photo upload was separately tested with live Azure: meter-number lookup, database previous value, protected photo access, invalid decreasing value rejection, draft saving, explicit confirmation, and delivery of previous/new readings through RabbitMQ. No database migration or data reset is needed. Raw photos, serials, private OCR responses, and keys are excluded from the repository. See `evidence/mechanical-ocr-tests.json` and `evidence/mechanical-ocr-http.json`. Earlier verification records below describe previous versions.

Verified on Windows on 7–8 November 2026, using .NET SDK 10.0.403 / ASP.NET runtime 10.0.14, MySQL 8.0.42, and RabbitMQ 4.4.0. Tests used an isolated local MySQL instance and broker, separate from the user's existing databases.

## Automated checks

- **45 .NET tests passed in Release configuration**, including three opt-in integration tests using real MySQL/RabbitMQ. No skipped tests in the recorded integration run. The photo-identification tests use injected OCR responses; they do not claim a live Azure call.
- **3 browser-behavior unit tests passed** with Node's built-in test runner: no false update notice when opening a form, events during an in-flight fetch trigger another read, and unfinished input is not replaced.
- The HTTP workflow checks used real running MVC applications, actual login/anti-forgery forms, separate databases, and RabbitMQ. They verified registration, assignment, request draft CRUD, submission/decision, reading confirmation, both billing formulas, invoice creation, failed payment, successful settlement, and repeated checkout.
- Main Client and Admin routes returned successful pages. Collector access to plan management was denied. A customer could not retrieve another customer's invoice. A mutation without an anti-forgery token was rejected.
- A final run passed **40 Release checks**, covering readiness, public/authenticated pages, requested-plan names, and publish output. Both applications published successfully; the published folders excluded local credentials, uploaded photos, and data-protection keys.

Run the .NET tests with `dotnet test GenPower.sln`. See the README for the optional integration environment variables. For the live-update unit tests, install Node.js and run `node --test tests/browser/live-updates.test.cjs`; Node is not needed to run either MVC application.

## Correctness and failure recovery

| Scenario | Observed result |
|---|---|
| Metered invoice | Starting 1000, confirmed 1100, rate 0.35 → 35.00 USD |
| Fixed invoice | 50.00 USD with no meter/consumption fields |
| Duplicate period | Second invoice for the same subscription/month rejected |
| Unconfirmed reading | Invoice creation rejected |
| Failed payment | Result recorded; invoice paid amount remained zero |
| Repeated successful checkout | One successful ledger transaction; no double charge |
| Two concurrent upgrades with only 5 A available | One approval, one rejection; generator stayed at its 15 A limit |
| Duplicate meter assignment | Second customer's assignment rejected |
| Admin plan CRUD | Create/edit/delete propagated to Client's local catalogue |
| Same envelope replayed through RabbitMQ | Logged as duplicate; paid invoice remained paid |
| Malformed JSON | Sent to the Admin DLQ |
| Persistence error | Three retries followed by DLQ; no committed processed marker |
| Admin stopped | Profile update retained in admin.inbox and applied after restart |
| Client stopped | Invoice retained in client.inbox and received after restart |
| RabbitMQ stopped | Broker port confirmed unreachable; profile change and pending Outbox persisted |
| RabbitMQ restarted | Outbox publication resumed; Admin received the saved update |
| Database isolation | Both restricted runtime accounts were denied access to the other schema |
| Invalid image upload | Non-image bytes disguised as PNG rejected |
| Valid PNG upload | Private reading draft created; missing OCR configuration clearly reported |
| Anonymous photo access | Redirected to authentication |
| Excel export | Downloaded filtered report contained billed 85, collected 35, outstanding 50, matching its on-screen table |

## Browser inspection

The isolated in-app browser was used to inspect resident sign-in, the resident dashboard, a paid metered invoice, staff sign-in, subscriptions, filtered reports, chart rendering, and Excel download. A profile change appeared on the already-open Admin subscriptions page through SignalR without manual refresh. The Admin page had no captured JavaScript errors during the report check. A narrow 375-pixel viewport showed the staff request page without page-level horizontal overflow.

Screenshots are actual running application captures using test records:

- `screenshots/resident-overview.jpg`: resident dashboard at desktop width.
- `screenshots/metered-invoice.jpg`: confirmed consumption and paid invoice.
- `screenshots/admin-report.jpg`: filtered chart and summary table.
- `screenshots/admin-mobile.jpg`: staff meter review at mobile width.

The subsequent interface redesign is documented in `UI-DESIGN.md`. Its additional captures show both dashboard themes, subscribers, meter readings, a plan editor, and the resident mobile layout. A fresh Release build and all 21 .NET tests passed after the redesign. Browser checks also verified real page search, status filters, theme persistence, mobile keyboard navigation, and a profile update appearing live in Admin.

`evidence/filtered-report.xlsx` is the downloaded workbook. JSON verification records and the .NET test result file accompany this document. Test records intentionally include approved/rejected/failed outcomes; they are not production customer data.

## Photo and manual meter entry

`METER-READINGS.md` describes the separate **Read from photo** and **Enter manually** paths. The latest .NET run adds meter-number recognition, serial-versus-kWh handling, protected temporary photo receipts, and a real-database photo/manual confirmation round trip. Twenty additional MVC/HTTP checks against both apps and RabbitMQ are recorded in `evidence/meter-scan-http.json`. With OCR deliberately unconfigured, they verified exact-number fallback, private photo access, saving/confirming a photo reading, manual entry without a photo, and resident histories of 1000 → 1100 and 1100 → 1150 kWh.

The browser checked upload without selecting a resident, exact-number resident lookup, the previous/new/consumption preview, and a manual form whose file input is not required. The manual form fit a 375-pixel viewport without page-level overflow. Current examples are `screenshots/meter-photo-review.jpg` and `screenshots/manual-reading-entry.jpg`; the photo capture clearly shows the fallback with OCR unavailable.

## Explicit remaining external checks

**Azure OCR:** superseded by the live verification on 9 November 2026. Five supplied photos were processed with the configured Azure resource, and all six complete counters matched the expected whole-number readings. The actual MVC upload/confirmation flow was also exercised against Azure, isolated MySQL, and RabbitMQ. See `METER-READINGS.md` and `evidence/mechanical-ocr-http.json`.

**Docker:** Compose and Dockerfiles are included. Docker was unavailable in this environment, so containers were not built or run. The native Visual Studio/MySQL/RabbitMQ setup is the verified runtime path.

The verification demonstrates the academic workflows, not production-scale operation or a guaranteed grade. Rehearse the demo and be ready to explain the design decisions.

## Earlier plan request eligibility follow-up — 8 November 2026

This historical prerequisite was replaced by the resident initial-plan workflow documented below.

A new resident had no initial subscription. Read-only checks confirmed four active plans in Admin, four synchronized plan copies in Client, the resident profile delivered to Admin, and no pending outbox messages. The empty selector resulted from the initial assignment prerequisite.

The request list and edit page now explain missing assignment, avoid rendering an unusable form, and distinguish an assigned resident with no alternative plans. Available options retain the same billing-type restriction. Eligibility fields are server-populated and cannot be supplied by form binding.

Validation: 46 .NET tests passed, 3 optional integration tests were skipped because isolated integration-test settings were not supplied, and 0 failed. This includes four new eligibility cases. Five HTTP checks passed against the updated Client build, including rejection of a forged subscription flag without creating a draft. A browser check confirmed the rendered assignment message. No subscription or billing records were created or changed for the user's account.

Evidence: `evidence/request-eligibility-tests.trx`, `evidence/plan-request-http-checks.json`, and `screenshots/plan-request-awaiting-assignment.png`. Earlier integration evidence above remains the record of those separately configured runs.


## Resident initial plan selection and approval — 8 November 2026

The resident can now choose a first plan before any subscription exists. The earlier waiting-for-staff prerequisite above is superseded. Both updated applications retain the original two-database, eight-message architecture. Existing schemas were backed up and altered to permit a null request SubscriptionId; no existing business records were removed and no subscription was assigned to the user's account by these checks.

The final Debug solution build passed with zero warnings and zero errors. All **51 .NET tests passed**, with zero skipped and zero failed, using isolated MySQL schemas and a separate RabbitMQ virtual host. Twenty-three additional real MVC/HTTP workflow checks passed: both billing options and prices, optional initial notes, draft editing/deletion, billing-option validation, broker delivery, one pending request, exact selected-plan activation, repeated approval, required and unique metered assignment, rejection without a generator or subscription, choosing again after rejection, generator capacity, existing plan changes, direct Admin assignment, and drained outboxes.

Browser checks selected a Fixed plan as an unassigned resident, saved and submitted it, switched the Admin rejection/approval fields, approved it with a generator, and confirmed the resident's active subscription and Approved request history. The dashboard showed Fixed Essential, 5 A, and 50.00 USD/month. Final compiled HTML checks verified corrected plan labels and accurate invoice guidance after activation. These checks used separate test data; the user's real account and subscription choice were preserved.

Evidence: `evidence/test-results.trx`, `evidence/initial-subscription-http.json`, `evidence/initial-subscription-browser.json`, `screenshots/initial-plan-choice.png`, and `screenshots/initial-subscription-approved.png`.

The local database update is already applied. Stop and restart both apps in Visual Studio to rebuild and load the updated shared contract and screens. No SQL needs to be run again. The Docker limitation remains; live Azure OCR was subsequently verified in the mechanical-counter update.


## Monthly billing, saved prices, reading edits and capacity — 8 November 2026

The final solution build passed with zero warnings and zero errors. All **52 .NET tests passed**, none skipped and none failed. This includes a new real-MySQL regression that changes monthly and catalogue prices, issues a later invoice, preserves the earlier invoice snapshot, skips a repeated run, and verifies the resident/month unique database key independently of subscription ID. Twenty-three initial-plan workflow checks and **38 additional monthly billing/reading/capacity HTTP checks** passed against isolated apps, MySQL schemas and RabbitMQ virtual host.

The new checks cover fixed/metered/resident filters, late confirmed readings, reruns and simultaneous generation, per-month pricing, immutable issued totals and report amounts, payment settlement after a rate edit, stale/unauthorized/unverified corrections, protected invoiced and older readings, default month filtering, and Admin/Manager-only price editing. Concurrent initial approvals, a full-generator upgrade, and attempted capacity reduction all respected the amperage limit.

Browser checks verified the current controls are used even when Generate is pressed before Apply filters; a repeat generated zero invoices and skipped the existing resident/month invoice. Changing a saved rate left the issued totals unchanged. The month filter and an explicit Edit action were checked, and a confirmed correction preserved the previous 1100 value while changing the new reading from 1200 to 1210. Screenshots capture the actual test screens.

The existing-installation migration was rehearsed on disposable prior-version schemas. It preserved invoice snapshots, recovered only uniform matching historical rates, declined to infer conflicting historical rates, and installed both resident/month unique indexes. Both local databases were then backed up and updated; their existing invoice snapshots and private connection settings were preserved. No actual customer invoice or reading was generated or edited by the tests.

Evidence: `evidence/test-results.trx`, `evidence/monthly-billing-http.json`, `evidence/monthly-billing-migration.json`, `evidence/monthly-billing-browser.json`, and `screenshots/monthly-billing.png`, `monthly-billing-repeat.png`, `monthly-prices.png`, `reading-month-filter.png`, `confirmed-reading-edit.png`. Restart both apps in Visual Studio to load the update. The Docker verification limitation remains. Azure OCR was subsequently verified in the mechanical-counter update.


## My plan, optional reasons and working demo receipts — 9 November 2026

The solution built with zero warnings and zero errors. All **53 .NET tests passed**, none skipped and none failed, including the new cancellation/reactivation test that verifies amperage is released once and historical invoice reports retain their original generator. The previously established 61 initial-plan and monthly-billing workflow checks passed again, followed by **32 new My plan/checkout checks**, for **93 HTTP workflow checks** in total.

The new checks exercised the active-plan card, blank resident messages and blank Admin decision reasons, Fixed/Metered replacements while the old plan stays active, required and globally unique meters, cancellation rejection/approval, repeated cancellation, reapplication on another generator, retained meter ownership/history, historical invoices/reports, and generator limits. Checkout checks covered failed, cancelled and successful receipts, private receipt access, paid-invoice redirects, repeated and concurrent payment submissions, saved successful payments while Admin was stopped, and exactly-once confirmation after Admin recovery. All these checks used isolated test databases and a separate broker virtual host.

The browser preview tool timed out twice and reset its session. Visual inspection of this revision could not be completed; no new screenshot or browser pass is claimed. The actual running page HTML, forms, redirects and record changes were verified by the automated HTTP checks.

The migration was rehearsed against prior-version schemas. Both actual local schemas were backed up and updated; existing invoice inputs/amounts, subscriptions, meter and payment records, and private local connection settings were preserved. Existing initial requests were classified and invoice generator references backfilled. No actual user's plan was cancelled/replaced, and no actual user's invoice was paid by these tests.

Evidence: `evidence/test-results.trx`, `evidence/my-plan-http.json`, `evidence/my-plan-migration.json`, `evidence/my-plan-preview.json`. Stop both applications in Visual Studio, rebuild the solution, and start both apps to load the changed shared contract and compiled views. No manual SQL needs to be run for the updated local installation.


## Manager ownership, neighborhood coverage and compact reviews — 9 November 2026

The final ownership revision built with zero warnings and errors. All **54 .NET tests** passed with real isolated MySQL/RabbitMQ dependencies and no skipped tests. The established **93 HTTP checks** passed again, followed by **37 ownership/location/UI checks**, including a real SignalR WebSocket isolation check, for **130 HTTP checks** in total.

Two separate Manager workspaces and their teams were exercised. Guessed URLs, forged updates/approvals, role escalation, foreign subscriptions, invoice/reading/photo endpoints and owner catalogues were isolated. Staff/Collector creation forced the creating Manager's team. Area matching, owner-specific plans, exact capacity, over-capacity rejection, coverage edits, profile moves, cancellation/reapplication across owners, retained historical invoice/reading ownership and global resident/month invoice uniqueness were verified. Scoped report and Excel export requests succeeded. SignalR delivered a profile change to Admin and the correct owner while another Manager received no event.

Browser inspection succeeded for centered account pages, compact collapsed requests, click-to-expand review, searching request cards and dark mode. Captures are `screenshots/registration-areas.jpg`, `screenshots/manager-requests-compact.jpg` and `screenshots/manager-request-expanded-dark.jpg`. These are disposable test records in isolated databases. The final minor presentation changes group the address field and preselect the resident's chosen generator; server-side ownership checks remain unchanged.

Evidence: `evidence/test-results.trx`, `evidence/manager-areas-http.json`. The runtime's optional EF model warning for the deliberately global meter registry is explained in `ARCHITECTURE.md`; access to meter operations first requires an authorized subscription or reading.

Deployment and the requested Admin-only reset are a separate local step. The updater checks for stopped apps, verifies file hashes, backs up both actual schemas and changed files, preserves the Admin password hash and root connection settings, disables demo seeding, migrates the schemas and removes other test records/GenPower queue contents. Until that updater runs successfully, the Visual Studio installation and its databases have not been reset by this revision.

The local updater was rehearsed against disposable prior-version databases and a copied project. Backups, schema migration, unchanged Admin password hash, Admin-only account retention, empty business records, disabled demo seeding after both apps restarted, targeted queue purging and repeat-run protection all passed. `evidence/manager-areas-reset-rehearsal.json` records the result. The final 54-test .NET run includes a shipped ownership/query-filter/mutation-guard/history regression.


## Manager-owned service areas — 9 November 2026

All 55 .NET tests passed against isolated MySQL/RabbitMQ dependencies, including the new area ownership regression. Twenty-one migration/HTTP checks passed: managers can create/edit their own areas, Admin must assign a valid Manager, lists and guessed edit URLs are isolated, forged owner changes are rejected, generator coverage is owner-matched, referenced-area reassignment is blocked, Staff/Collectors cannot manage areas, and public catalogue copies still contain all owners' available areas. A prior-schema rehearsal preserved area IDs/names/status/versions and inferred only unambiguous coverage owners.

Browser checks verified the Manager service-area navigation, add/edit access, direct area-management links from generators, mandatory Admin Manager selector, owner-dependent generator choices, and clearing/disabling foreign checkbox selections when changing owners. Screenshots and evidence are `screenshots/manager-owned-service-areas.jpg`, `screenshots/admin-service-area-owner.jpg`, `evidence/service-area-http.json` and `evidence/service-area-browser.json`. All browser test records were disposable.

The incremental deployment backs up both GenPower databases, adds only the area-owner column/backfill, and verifies that table counts, existing account/password/security-stamp data, original area fields, and private local settings remain unchanged. It performs no database reset or queue purge. The local deployment result is recorded separately after applying the update.


The local Visual Studio installation was backed up, rebuilt with zero warnings/errors, and migrated successfully. Both apps started against their actual configured databases and RabbitMQ. Account/password/security-stamp data, business table counts and local settings were verified unchanged by the migration. `evidence/service-area-local.json` records the successful deployment/startup checks. No manual SQL is needed for this local installation.


## Map coverage update — 9 November 2026

The current map version built with zero warnings/errors. All 59 .NET tests passed, with none skipped, using isolated MySQL and RabbitMQ. The additional HTTP checks passed through both MVC applications, including a deliberately incorrect Client coverage projection that Admin independently rejected at approval. The data-preserving migration was rehearsed on previous-version schemas. See `MAP-COVERAGE.md` and the map evidence files. Automated visual browser verification was unavailable; no visual verification is claimed for this update.


The local project update was installed with a backup of both databases. Both apps were rebuilt with zero warnings/errors, started successfully against the configured local MySQL and RabbitMQ, and passed readiness/login-page checks. Migration checks preserved account/password/security-stamp data, business record counts, old area fields and local configuration files. `evidence/map-local.json` records these checks. The local map migration is already applied; no manual database reset is needed.


## Stripe, Maintenance and authorization update — 9 November 2026

All 68 .NET tests passed with no skips. An additional 77 isolated two-app HTTP checks covered map regression, fixed/metered Maintenance, issue-date rates and immutable history, reports, role and record ownership, collector draft restrictions, role escalation, CSRF, friendly errors, and real Stripe test API session creation/retrieval. Fake success claims and amounts were not accepted as payment confirmation. Both SQL migrations were rehearsed without changing prior invoice amounts. A human has not yet typed a test card into the hosted browser form. See `evidence/billing-security-checks.json` and `evidence/billing-security-tests.trx`.


The actual local project was backed up, restored, rebuilt with zero warnings/errors and migrated successfully. Both apps passed readiness and login-page startup checks against their real configured MySQL and RabbitMQ services. Account/password/security-stamp data, existing record counts and historical invoice totals were verified unchanged. Root connections and the user's private Stripe settings were preserved. See `evidence/billing-security-local.json`. No database reset or manual SQL is needed for this local installation.

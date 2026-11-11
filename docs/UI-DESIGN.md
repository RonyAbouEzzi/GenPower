# GenPower interface

Both MVC applications use the visual direction supplied by the project owner: teal and cyan energy branding, lime highlights, soft cards, icon navigation, illustrated sidebars, and matching light and dark themes. The same components extend to sign-in, registration, profile, request, invoice, checkout, plan, generator, reporting, and diagnostic pages.

## Palette

| Token | Light | Dark |
|---|---|---|
| Background | #F5F9F6 | #071419 |
| Sidebar | #E8F3EE | #0C2026 |
| Surface | #FFFFFF | #142B31 |
| Primary | #087F70 | #C7FF30 |
| Secondary | #0789AF | #35D7E6 |
| Accent | #C7F53C | #C7FF30 |
| Text | #132A2A | #F3FAF7 |
| Border | #D9E7E1 | #294149 |

Theme choice is saved locally in the browser and applied before the stylesheet loads. Chart colors follow the selected theme. All browser assets are local; neither UI needs an external font or image CDN.

## Screens and behavior

- **Admin overview:** generator/subscriber totals, confirmed consumption, collected invoice amounts, monthly usage and collection charts, billing-option distribution, recent readings, tasks, and generator capacity.
- **Subscribers:** customer/plan/meter list with a selected subscriber's contact and connection details alongside it.
- **Meter readings:** summary cards, draft/confirmed filters, confidence/status badges, and a separate photo/value review with an explicit human confirmation.
- **Resident overview:** actual confirmed usage, latest bill, balance, assigned capacity, usage history, quick actions, billing summary, recent invoices, and connection details. Fixed subscriptions show their agreed amount and explain that readings are unnecessary.
- **Search:** the header searches table records on the current page. Ctrl/Cmd+K focuses it. It is explicitly labeled as a page search.
- **Mobile:** navigation opens from the menu button. Closed navigation is inert for keyboard users. Escape closes it and returns focus. Wide tables scroll inside their panels.
- **Live updates:** refreshed content preserves active table searches and reading filters. Incoming messages do not overwrite unfinished forms.

The dashboards use the application's stored records. Empty histories show an explanation; a single recorded month produces a single chart point. There are no invented growth percentages, appliance estimates, fuel alerts, or maintenance records.

## Presentation files

Each application owns its own copies of the presentation files, preserving the two independently deployable apps:

- `Views/Shared/_Layout.cshtml`: shell, role-aware navigation, account menu, search, and theme controls.
- `Views/Shared/_Icons.cshtml` and `Infrastructure/IconTagHelper.cs`: local SVG icon system.
- `wwwroot/css/site.css`: theme tokens, components, and responsive layouts.
- `wwwroot/js/theme.js`: initial theme choice.
- `wwwroot/js/ui.js`: charts, page search, status filters, mobile navigation, and photo previews.
- `wwwroot/js/site.js`: SignalR updates and billing-option form behavior.
- `wwwroot/images/`: logo and project-authored SVG illustrations.

Business rules, billing formulas, database ownership, payment handling, and RabbitMQ contracts remain in their existing layers.

## Redesign verification

The solution compiled in Release with zero warnings and errors. All 21 .NET tests passed, including the real MySQL/RabbitMQ integration checks, and all three live-update JavaScript tests passed.

Browser checks covered light/dark rendering, persisted theme selection across navigation, desktop and 375-pixel phone layouts, subscriber search (one matching record from eight), reading filters (zero drafts/four confirmed), keyboard closing of mobile navigation, fixed-plan field switching, filtered reporting, and the resident profile form. The profile update appeared on the already-open Admin detail panel through RabbitMQ and SignalR. No JavaScript errors were captured on the inspected Admin and resident screens.

Current captures are in `screenshots/`, including `admin-overview-light.jpg`, `admin-overview-dark.jpg`, `resident-overview.jpg`, `resident-overview-dark.jpg`, `subscribers-light.jpg`, `meter-readings-light.jpg`, `reading-review-light.jpg`, `plan-editor-dark.jpg`, and both mobile captures.

The residential house illustration was subsequently refined with a single roofline, consistent perspective, and aligned windows. `screenshots/residence-illustration.png` shows the current asset on both theme backgrounds; the earlier full-page captures show its previous version.

### Sidebar height and scrolling

The navigation rail uses the available viewport height without a visible scrollbar. Wheel, touch, and keyboard scrolling remain available on unusually short screens so every navigation link stays reachable. Shorter windows use tighter spacing and smaller illustrations; promotional content is omitted when a long staff menu needs the space. The page scrollbar and table scrolling are unchanged.


The manager/location revision adds centered account registration/sign-in, logical address grouping, compact native details/summary request reviews, request-card search, ownership selectors, neighborhood choices and generator coverage forms. The existing teal/cyan/lime themes are retained. See the latest screenshots and `MANAGERS-AND-AREAS.md`.


## Resident plan layouts ? 10 November 2026

My plan uses a compact subscription summary with a small image, plan identity, rate and Maintenance, connection facts, and one Change plan action. Cancellation remains a separate subdued action. Request history shows concise rows; messages and decision reasons expand through native Details controls. Empty, pending and cancelled states retain their existing workflows.

Plans presents available offers as comparison rows grouped by generator. Location is a single compact line, and All plans, Metered and Fixed monthly are filter tabs. Each row shows capacity, price, Maintenance, and the existing eligibility result. Fixed plan prices include Maintenance with the base amount shown underneath. Optional custom image URLs remain supported; default or broken images use a quiet icon in resident views.

The visible Home overview introduction, greeting and View all bills button were removed. Overview begins with the existing summary cards; its heading remains available to assistive technology.

Validation for this presentation update: the installed solution built with zero warnings and errors, and six ad hoc checks rendered the compiled MVC views for active, empty, pending and cancelled subscriptions, catalogue availability/pricing, and the Overview section removal. Browser inspection covered My plan and Plans in both themes, the Metered filter, and the final Overview layout. No database, authorization, billing, or approval rules changed. Earlier full-page screenshots in this document show historical layouts.


## Invoice and plan review ? 11 November 2026

The resident plan review now offers Submit for approval directly, with Save draft as a secondary action. Both invoice detail screens use a white paper layout within the existing app theme, with itemized electricity and Maintenance, dates, subscriber details, payment status, total and balance due. Download PDF returns a server-generated A4 document using the same recorded invoice data. Fixed and metered PDFs, historical prices, payment balances, foreign-resident/manager access, repeated submissions, and Arabic name rendering were checked against isolated databases. See `INVOICE-EXPORT.md` and `evidence/invoice-workflow.json`.

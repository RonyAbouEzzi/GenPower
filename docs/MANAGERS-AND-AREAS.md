# Legacy deployment note

This reference predates the single-host migration. Current management pages are at port 5101 under `/Management`; port 5102 now belongs to DieselFlow. Use [MIGRATION.md](MIGRATION.md) for the current database setup. Do not use the old reset procedure on the new deployment.

# Manager workspaces and map coverage

GenPower still has two MVC applications, two independent MySQL databases, and the original eight routed messages. Ownership and locations extend those existing workflows.

## Access

| Role | Access |
|---|---|
| Admin | All owners, operational records, service areas, team accounts and diagnostics |
| Manager | Own service areas, generators, plans, subscribers, requests, readings, billing and reports; may create Staff/Collector accounts for their own team |
| Staff | Readings, invoices and reports within their assigned Manager's workspace |
| Collector | Reading entry, photo identification and confirmation within their assigned Manager's workspace; may only edit/confirm their own drafts |

Each Manager owns their workspace through their Identity user ID. Staff and Collector accounts carry a Manager assignment. Server-generated claims, EF query filters, mutation checks and controller authorization enforce these boundaries. Guessing another owner's URL or posting a foreign record ID does not grant access. Admin receives all live notifications; a manager's team receives only relevant notifications. Diagnostics remains Admin-only.

Invoices and readings retain their recorded owner and resident name. Cancellation followed by approval under another owner transfers the live connection, while historical invoices, readings and reports stay with the original owner. A new owner cannot issue a second invoice for the same resident/month. The meter number remains globally unique and owned by that resident, including after cancellation.

## Setup from an empty database

1. Sign in as Admin. Under **Team accounts**, add each Manager with a business/display name.
2. Under **Service areas**, place the pin at the generator location and set its coverage radius in meters. Admin must select a Manager; Managers create and edit their own coverage. A label is optional and is not used for matching.
3. Add a generator, choose its owner, enter its physical location and total capacity in amperes, and select active service areas assigned to that same owner.
4. Add Fixed and/or Metered plans to each generator with amperage and default prices. Owners select one of their generators when creating or editing a plan.
5. Create Staff/Collector accounts and assign their Manager, or let that Manager create their own team members.
6. Residents register with their map pin and full address. In **My plan**, select a generator whose coverage circle contains that pin, choose a billing option and plan, save a draft and submit it.
7. Admin or the selected owner expands the compact request row and approves/rejects it. Reasons are optional. Approval validates the plan's generator assignment, ownership, current coverage and remaining capacity. Metered activation also requires a globally unique meter number and starting reading.

An active plan replacement remains on its current generator. To move to another generator or owner, request cancellation first and apply again after approval. Coverage changes must keep all active residents inside the generator's remaining circles. A resident cannot change their pin or service address while a plan is active or a submitted request is awaiting a decision.

## Storage and messaging

Admin stores areas, generator coverage, owner assignments and authoritative operational data. Client stores its own resident area and public area/generator/plan copies. CustomerProfileUpdated carries AreaId; PlanChangeRequested carries GeneratorId; PlanCatalogueUpdated carries public areas, generator coverage/available amperage, business display names and owner-specific plans. No customer or financial records are added to the public catalogue. There is no cross-database query or direct app-to-app HTTP call.

Catalogue-changing operations use a common catalogue-first lock order followed by generator/customer/subscription locks. Business changes and their outbox messages commit together. Capacity is rechecked under generator locks. The database unique keys remain the final protection for meter numbers and resident/month invoices.

## Existing installation

Stop both applications before applying `database/migrations/20261109_manager_areas.sql` once. Fresh schemas already include these tables and columns. Unassigned legacy records remain Admin-only; a deliberate ownership migration is required if retaining those records. The requested local fresh-test reset instead backs up both GenPower schemas and preserves only the existing Admin login, role definitions and technical catalogue state. Demo seeding must stay disabled in both local configuration files.

The reset affects only GenPowerAdminDb and GenPowerClientDb and GenPower's four inbox/dead-letter queues in its configured local vhost. Other MySQL schemas and broker vhosts are outside its scope.


## Service areas belong to a Manager

Managers can open **Service areas** from their navigation, add an area with ownership assigned automatically, and edit their own areas. They cannot view or change another Manager's area records. Admin sees every area, with its Manager, and must select a valid Manager when adding or editing one. Staff and Collectors cannot maintain areas.

The generator form offers **Add service area** and **Manage service areas** links. Its checkboxes follow the selected owner. Changing owners clears and disables foreign area selections. The server independently rejects coverage assigned to a different Manager. Referenced areas cannot be transferred to another owner while their old generator coverage exists; active resident coverage remains protected.

Apply `database/migrations/20261109_service_area_owners.sql` once to existing installations after the earlier manager/location migration. It adds area ownership and infers an owner only where all covering generators share one assigned Manager. Unused or ambiguous legacy areas remain Admin-only until assigned. Existing names, statuses, versions, accounts and billing records remain intact. This incremental update does not reset either database, change passwords/settings, seed demo data or purge queues.

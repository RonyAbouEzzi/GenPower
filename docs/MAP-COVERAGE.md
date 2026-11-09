# Map coverage

## Setup and resident flow

1. Admin creates a Manager. The Manager opens **Service areas**, chooses a map point and a radius in meters, and saves. Admin can do the same but must select the Manager. The coverage label is optional.
2. In **Generators**, select the coverage circles belonging to that owner. Each circle uses the generator location as its center. Multiple circles can be attached where needed; eligibility uses their union. The text location is a display address, not a matching key.
3. Residents choose an explicit pin during registration. The map initially displays Beirut without selecting a location. They can click the map, drag a pin, place it at the map center, or explicitly request browser location access.
4. **My plan** lists active generators with an active coverage circle containing the resident's coordinates. Plans remain scoped to the selected generator owner. The resident submits the choice for approval.
5. Admin independently checks geographic coverage, ownership and available amperage before activating the requested plan. Posted generator IDs cannot bypass these rules.

## Locked location

An unassigned resident can change the pin and service address in **My profile**. An active plan or submitted request locks both. Full name and phone remain editable. The server rejects forged location changes, including a move within the same circle. Locking during pending approval prevents a location from changing between submission and activation. Approved cancellation unlocks the location after its subscription update arrives; existing billing records remain intact.

## Existing installations

Apply `database/migrations/20261109_map_coverage.sql` once after the earlier Manager and service-area-owner migrations, with both apps stopped. Fresh `admin.sql` and `client.sql` already contain the columns and the per-Manager coverage label index. Ordinary SQL initialization is not a schema migration.

The incremental update preserves accounts, passwords, local settings, invoices, requests and old labels. Coordinates are nullable for legacy rows and are never invented. Managers must configure old coverage on the map; unassigned residents select their real location in their profile. An existing active connection without a recorded location remains locked and requires verified data correction before future geographic changes. Legacy AreaId fields remain only for historical compatibility and are not used to determine eligibility.

## Architecture and enforcement

The project retains two MVC apps, two databases and eight routed message types. `CustomerProfileUpdated` now carries coordinates; the existing catalogue snapshot carries circle centers and radii. Each app reads only its own database. A shared Haversine distance helper checks circle membership with finite-coordinate and radius validation. Admin is authoritative for approval. Coverage and generator edits cannot exclude current active residents from the remaining circles. Existing catalogue-first transaction locks serialize approval and coverage changes.

Leaflet is vendored locally. OpenStreetMap background tiles load on demand with visible attribution. No tile prefetch or offline cache is implemented. Configure `Maps:TileUrlTemplate` for a different compatible provider; apply that provider's attribution and usage requirements as needed. Browser geolocation is requested only after clicking **Use my location**. No external geocoding or address search is used.

## Verification

59 .NET tests passed against isolated MySQL and RabbitMQ with no skipped tests. Separate two-app HTTP checks cover migration preservation, valid pins, mandatory Admin ownership, profile replication, geographic filtering, forged generator selection, independent Admin approval validation, pending/active locks, contact updates, safe coverage edits, and cancellation/unlocking. See `evidence/map-coverage-checks.json` and `evidence/map-tests.trx`.

Automated browser preview was unavailable because the computer-use tool could not verify the current browser address. The map screen requires a final visual check in a normal browser; server behavior and rendered HTML were tested.

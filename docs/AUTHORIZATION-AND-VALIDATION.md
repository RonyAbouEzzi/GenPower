# Authorization and validation

## Role boundaries

Admin remains the authorized supervisor across all owners, as originally requested. Opening a Manager-owned record as Admin is intentional; changing a URL does not impersonate a Manager or alter the signed-in identity. Managers can read and modify only their own workspace. Staff and Collectors inherit one Manager assignment and cannot access management-only routes. Residents can read/pay only their own invoices and receipts in the separate Client app.

Server-side role attributes and a fallback authenticated policy protect routes. Manager claims come from server-side Identity records; posted IDs and query parameters do not select the current workspace. EF filters, locked workflow queries, ownership validation, and SaveChanges guards enforce boundaries. Team creation rejects foreign Manager assignments and role escalation. SignalR groups are assigned by server identity; clients cannot join arbitrary owner groups.

## Validation and errors

Forms validate required fields, length, ranges, billing choices, decimal precision, dates, coordinates, coverage, available capacity, meter uniqueness, invoice uniqueness and pending requests. Maintenance accepts 0 to 1,000,000 USD with at most two decimals. Pricing edits carry concurrency versions, so stale forms cannot silently replace newer rates. Request validation summaries remain visible even if there are no eligible plans.

Mutating forms require CSRF tokens. The signed Stripe webhook is the narrowly scoped exception. Rejected/expired forms, missing records, forbidden pages, oversized requests and unexpected failures have plain-language pages. External payment failures and unavailable database errors have safe form messages. Unexpected errors show a reference ID without exposing stack traces or credentials. Health checks remain explicitly anonymous and return only standard readiness status.

## Verification and limits

The isolated HTTP checks attempt cross-owner GET and POST access, role escalation, foreign team assignments, unauthorized Staff/Collector pages, another resident's invoice, fabricated payment callbacks, and missing CSRF tokens. They verify that Admin retains intended global access, Collectors cannot edit others' drafts, and invalid/stale prices show clear messages. These tests provide evidence for the implemented boundaries; no claim of absolute or exhaustive security is made.

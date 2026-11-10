# My plan: applications, replacements and cancellation

**My plan** shows the active subscription, generator, billing option, amperage, meter number when applicable, and request history. The separate **Plans** navigation page is the catalogue for choosing a first plan or a replacement.

## Apply for a plan

Open **Plans** or choose **Apply for a plan** from My plan. Use **All plans**, **Metered**, or **Fixed monthly** to filter the cards. Only generators covering the resident's saved map pin are included, with each generator's owner's active plans grouped beneath it. Each card shows capacity, billing rate, Maintenance per invoice, and the fixed monthly total including Maintenance when applicable. Choose a card, review the selected generator and plan, and optionally add a message. Save a draft, then Submit for approval from My plan. The plan selector dropdown has been removed. Admin or its owner approves the selected generator and, for a first metered assignment, its meter number and starting reading. A decision reason is optional for both approval and rejection. The meter number is unique across all residents, including cancelled connections.

## Replace an active plan

Choose **Request a new plan** or **Request a replacement** to open the Plans catalogue. The current plan is marked on its card and cannot be requested again. The existing plan remains active while the new plan is reviewed. Residents can choose another capacity or switch between Fixed and Metered billing. Only one submitted request can await review at a time.

Approval changes the current connection rather than creating a second subscription. Generator allocation changes only by the difference in amperage and cannot exceed capacity. A Fixed-to-Metered replacement requires a meter if the resident does not already have one. Switching to Fixed preserves the old meter and reading records but hides that meter from the current fixed subscription snapshot.

An older initial application that reaches Admin after a direct assignment is reviewed as a replacement of the now-active subscription. The Admin page shows the active plan and generator so this effect is explicit.

## Cancel an active plan

Choose **Cancel my plan**, optionally enter a message, confirm the cancellation, and submit it. The plan remains active until Admin approves. Rejection leaves the connection and capacity unchanged. Approval changes the subscription to Cancelled and releases its allocated amperage exactly once. No generator or meter needs to be entered for a cancellation decision.

Existing invoices, outstanding balances, payments, meter ownership, confirmed readings and request history remain intact. Outstanding invoices can still be paid through the demonstration checkout.

## Apply again after cancellation

The page shows that the previous plan is cancelled and offers **Apply for a plan**. Admin can activate the chosen plan on an eligible generator. The customer keeps the same subscription identity, so historical links and the resident/month invoice uniqueness rule are preserved. A previously assigned meter remains owned by that resident and resumes from its last confirmed reading if metered billing is selected again; it is never reset or transferred to another resident by reapplication.

Each issued Admin invoice now retains its generator ID as a snapshot. Historical reports therefore stay assigned to the original generator even if a cancelled connection is later activated on a different generator.

## Messaging and database update

Both apps still have separate databases and use the original eight message types. PlanChangeRequested now includes Action = Subscribe, Change, or Cancel. Existing messages without Action default to Change; a null SubscriptionId is interpreted as an initial application. Subscribe can also reference a cancelled subscription when reapplying. PlanChangeDecided returns the review result, and SubscriptionUpdated carries the active or cancelled connection snapshot.

Apply `database/migrations/20261109_my_plan.sql` once to existing schemas before starting both updated apps. It adds the action field and immutable invoice generator reference, classifies old initial requests, and retains all existing business records. The local installation is updated by the delivery workflow. Stop both apps, rebuild the solution, then start both apps in Visual Studio.


Ownership, neighborhood matching and fresh setup are described in `MANAGERS-AND-AREAS.md`. The latest existing-installation migration is `database/migrations/20261109_manager_areas.sql`.


## Catalogue eligibility and review

The Client `PlansController`, `PlanCatalogueService`, `PlanCatalogueViewModel`, and Razor `Views/Plans` keep browsing organized within MVC. They read the existing local projections through `IClientRepository`; there are no new databases, inter-app HTTP calls, schema changes, or message types.

Coverage always uses the authenticated resident's stored latitude/longitude. The query string cannot override the resident or their map location. The review action and draft POST recheck location, generator ownership, the active connection, current plan, pending request, and projected capacity. Existing subscribed amperage is credited for replacements on the same generator; Admin still makes the authoritative capacity check on approval.

A resident can browse other covering generators but must manage the existing connection before switching generators, consistent with the existing subscription rules. Cards clearly show a current plan, unavailable capacity, or an awaiting-decision state. Missing location and no matching offers have explicit recovery links.

Drafts can change their card selection through **Change plan**, preserving the request identity. Catalogue and review URLs enforce draft ownership. Submitted requests cannot be edited, and existing duplicate-pending protections remain in force. Current subscriptions stay active until a replacement or cancellation is approved.

Verified with 87 passing .NET tests and authenticated MVC workflow checks recorded in `evidence/plan-catalogue-http.json`. Browser visual preview was unavailable; HTML rendering, filters, form validation, card data, ownership, coverage, draft editing, and approval synchronization were exercised through the real applications.


## Plan images from URLs

Admin and the owning Manager can open **Plan catalogue → Add plan / Edit** and enter **Plan image URL (optional)**. Paste a direct HTTPS image URL, check the live preview, and save. Only the URL is stored: there is no image upload, server-side image fetch, or additional image service account.

The optional URL is stored in Admin's `plans.ImageUrl` and delivered through the existing `PlanCatalogueUpdated` message to Client's `plan_copies.ImageUrl`. `PlanSnapshot.ImageUrl` is an optional trailing field, so older messages without images remain readable. The project still uses eight routed message types and two independent databases.

The image appears on resident plan cards, the selected-plan review, and My plan, plus the owner's catalogue thumbnails. Active subscribers keep archived-plan artwork. Blank or broken URLs use local generator/home illustrations; clearing the URL restores the default. HTTPS, length, credentials-in-URL, and unsafe-scheme validation run on the server, and Razor safely encodes attributes. Images are lazy loaded without sending a referring-page URL.

Existing invoice amounts and prices are independent of artwork. The additive, repeatable migration is `database/migrations/20261110_plan_images.sql`; it only adds two nullable URL columns. Fresh schema scripts include them. Verification is recorded in `evidence/plan-images-http.json` and `evidence/plan-images-tests.json`.

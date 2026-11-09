# My plan: applications, replacements and cancellation

The resident navigation item and page are named **My plan**. It shows the active plan, generator, billing option, amperage, meter number when applicable, and request history.

## Apply for a plan

Choose **Apply for a plan**, select a generator covering your profile neighborhood, choose Fixed monthly or Metered, select one of that owner's active plans, and optionally add a message. Save a draft, then Submit for approval. Admin or its owner approves the selected generator and, for a first metered assignment, its meter number and starting reading. A decision reason is optional for both approval and rejection. The meter number is unique across all residents, including cancelled connections.

## Replace an active plan

Choose **Request a new plan** or **Request a replacement**. The existing plan remains active while the new plan is reviewed. Residents can choose another capacity or switch between Fixed and Metered billing. Only one submitted request can await review at a time.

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

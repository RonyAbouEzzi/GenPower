# Message catalogue

All eight contracts are in `src/GenPower.Contracts/Messages.cs`. Each uses the topic exchange **genpower.events**, durable queues, persistent publication, and a common JSON envelope:

```json
{
  "messageId": "GUID used for idempotency",
  "messageType": "PaymentResultRecorded",
  "schemaVersion": 1,
  "occurredAtUtc": "UTC timestamp",
  "correlationId": "GUID used to trace a workflow",
  "payload": { "contract-specific fields": "..." }
}
```

| Message | Direction | Routing key | Destination queue | Payload and purpose |
|---|---|---|---|---|
| CustomerProfileUpdated | Client → Admin | client.customer.updated | admin.inbox | Customer ID, name, email, phone, address, AreaId, version; create/update the local customer record |
| PlanChangeRequested | Client → Admin | client.plan.requested | admin.inbox | Request/customer/selected-plan/selected-generator IDs, nullable subscription ID, Action (Subscribe/Change/Cancel), optional message, submitted date; application, replacement or cancellation work item |
| PaymentResultRecorded | Client → Admin | client.payment.result | admin.inbox | Attempt/transaction/invoice/customer IDs, amount, currency, outcome, date; reconciliation |
| PlanCatalogueUpdated | Admin → Client | admin.plans.updated | client.inbox | Catalogue version, owner-specific plan snapshots, public areas, generators, service coverage and available amperage; resident generator/plan selection |
| SubscriptionUpdated | Admin → Client | admin.subscription.updated | client.inbox | Customer/subscription/generator/plan IDs and names, amperage, billing type/prices, optional meter, status, version |
| PlanChangeDecided | Admin → Client | admin.plan.decided | client.inbox | Request/customer IDs, Approved or Rejected, reason, date, version |
| MeterReadingPosted | Admin → Client | admin.reading.posted | client.inbox | Reading/meter/subscription/customer IDs, unique meter number, month, current/previous kWh, date, version |
| InvoiceUpdated | Admin → Client | admin.invoice.updated | client.inbox | Invoice/customer/subscription IDs, month, billing inputs, total/paid/currency/status, issued/due dates, version |

Queue `admin.inbox` binds to `client.#`; queue `client.inbox` binds to `admin.#`. There are no direct inter-app HTTP calls.

## Initial requests and existing subscriptions

`PlanChangeRequested.SubscriptionId` is null when the resident has chosen a first plan but has no subscription yet. Admin approves that exact selected plan after assigning a generator and, for Metered, a unique meter and starting reading. One transaction creates the subscription, records the decision, and queues the existing `SubscriptionUpdated` and `PlanChangeDecided` messages. Rejection sends only the decision and reason. Replacements and cancellations include the existing subscription ID and their Action. Reapplication can reference a cancelled subscription; activation reuses its identity. A request received after an initial direct assignment is shown as a replacement of the active plan. No new message type or direct database link is introduced.

Both apps must be updated together after applying the migrations for initial requests, monthly billing, and My plan. The latest is `database/migrations/20261109_manager_areas.sql`. Fresh SQL scripts already contain these fields. Existing PlanChangeRequested payloads without Action retain the default Change action; a null subscription ID identifies an initial application.

## Failures and replay

The direct exchange **genpower.dlx** routes `admin.failed` to **admin.dlq** and `client.failed` to **client.dlq**. Invalid or exhausted deliveries retain their original payload and receive an error header. Admin's Message activity page displays message IDs, statuses, details, and audit events. RabbitMQ Management displays the actual queue contents and depths.

To demonstrate a bad message, publish an invalid JSON payload to an inbox route in RabbitMQ Management and inspect the corresponding DLQ and logs. To recover a legitimate failed message, first fix its cause, inspect/export the payload with requeue enabled, and republish the same envelope/message ID on its original route. Confirm local persistence before removing the reviewed DLQ entry. Do not purge unrelated messages. A repeated replay of an already processed envelope is ignored.

The consumer processes one delivery at a time. Retry delays temporarily hold that inbox delivery; the maximum planned delay is 21 seconds plus processing time. Broker outages are recovered by reconnecting; unsent outbox rows remain in MySQL.

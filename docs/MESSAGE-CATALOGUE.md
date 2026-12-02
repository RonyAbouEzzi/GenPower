# RabbitMQ message catalogue

Topic exchange: `genpower.events`. Durable inboxes: `genpower.inbox` (binds `diesel.#`) and `diesel.inbox` (binds `genpower.#`). Direct dead-letter exchange: `genpower.dlx`, routing to `genpower.dlq` and `diesel.dlq` using the corresponding `.failed` key. Only these two business queue families are declared by the running applications.

| Contract | Direction | Routing key | Effect |
| --- | --- | --- | --- |
| DieselOrderPlaced | GenPower → DieselFlow | genpower.order.placed | Create/link external customer and order; no supplier login. |
| DieselOrderCancellationRequested | GenPower → DieselFlow | genpower.order.cancellation | Ask supplier to cancel the eligible remaining quantity. |
| DieselPaymentRecorded | GenPower → DieselFlow | genpower.payment.recorded | Reserve the invoice balance for Stripe Checkout, then post the verified payment or release the balance when checkout expires. |
| DieselDeliveryAcknowledged | GenPower → DieselFlow | genpower.delivery.acknowledged | Confirm cumulative recorded litres received. |
| DieselOrderApproved | DieselFlow → GenPower | diesel.order.approved | Approved quantity and agreed price/fee/rate snapshot. |
| DieselOrderRejected | DieselFlow → GenPower | diesel.order.rejected | Rejection with reason. |
| DieselDeliveryScheduled | DieselFlow → GenPower | diesel.delivery.scheduled | Trip ID, quantity and scheduled time. |
| DieselDeliveryProgressed | DieselFlow → GenPower | diesel.delivery.progress | In Transit, Arrived or Failed, with notes. |
| DieselDelivered | DieselFlow → GenPower | diesel.delivery.delivered | Trip actual quantity, cumulative delivered and remaining litres. |
| DieselOrderCancelled | DieselFlow → GenPower | diesel.order.cancelled | Cancellation accepted/declined, reason and authoritative order state. |
| DieselPriceCatalogueUpdated | DieselFlow → GenPower | diesel.prices.updated | Current supplier catalogue for estimating new orders. |
| DieselInvoiceUpdated | DieselFlow → GenPower | diesel.invoice.updated | Versioned delivery invoice, payments and credits snapshot. |
| DieselPaymentConfirmed | DieselFlow → GenPower | diesel.payment.confirmed | Authoritative pending/success/failed payment result. |

Contracts live in GenPower.Contracts. Every public diesel event has a GUID MessageId, also used by its envelope, plus a schema version, correlation ID and occurrence time. Timestamps use UTC; money uses decimal USD values. Owner IDs identify management accounts, never resident accounts. Orders use litres. Order/invoice snapshots have independent increasing versions; stale events do not overwrite current state.

Business writes and outgoing envelopes commit together. The outbox publishes persistent messages on a confirm-enabled channel with mandatory routing. The consumer uses manual acknowledgements, prefetch 1, a unique inbox identifier and a transaction covering both inbox insertion and business writes. Duplicate delivery is logged and acknowledged without applying the change again.

Transient failures retry after 1, 5 and 15 seconds, then the original envelope is published to the destination dead-letter queue before acknowledgment. Malformed/unsupported envelopes go directly to dead-letter handling. Failures are logged locally. When the other application is offline, durable queue messages wait for it; when the broker is offline, database outbox rows wait for reconnection.

Inspect the dead-letter payload and local Message activity before replaying it. Fix the underlying configuration/data issue first, then republish the original valid envelope to `genpower.events` with its original routing key and message identifier. A previously committed message is still a harmless duplicate. Do not blindly replay malformed input. The internal resident/management GenPower events are processed locally and are not cross-business RabbitMQ messages.

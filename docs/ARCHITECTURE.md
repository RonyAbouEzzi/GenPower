# Two business systems

```mermaid
flowchart LR
  R[Residents] --> G[Genpower.clientapp: one MVC app]
  O[Generator owners and staff] --> G
  G --> GD[(GenPowerDb)]
  G <-->|Durable business events| Q[RabbitMQ topic exchange]
  Q <-->|Durable business events| D[DieselFlow: supplier web host]
  D --> DD[(DieselSupplyDb)]
  C[Direct diesel customers] --> D
  S[Supplier employees and drivers] --> D
```

GenPower includes its resident portal at root routes and the existing management module in the `Management` MVC area. These are two role-specific sections of one application. Both sections compile directly into `Genpower.clientapp.csproj`, with one startup file. Management code is grouped within the same MVC folders and its views use an MVC area; assets are served from `wwwroot/management`. `diesel.adminapp.csproj` directly includes its controllers, data, services, interfaces and models. There are no separate management, domain, application or infrastructure projects for these apps. Two preserved Identity stores share the GenPower database with distinct table prefixes and cookies; route selection determines which account is authenticated. IDs and password hashes are not remapped.

GenPower's legacy eight internal events now pass through a durable local dispatcher. Writes remain in the same database transactions as the originating business changes. The existing handlers maintain resident views and notifications without using RabbitMQ. Diesel integration has a separate outbox/inbox and owner-scoped local projections.

DieselFlow keeps its entities, business services, database access and MVC screens within the single `diesel.adminapp` project. It has its own Identity users, five roles, customer addresses, warehouses, tanks, reservations, trucks, deliveries, invoices, payment ledger, notifications and audit records. Customer records linked from GenPower use `(Source, ExternalOwnerId)` rather than email. They have no supplier login.

## State and money

Approval locks the order and tank before reserving available litres. Loading moves physical fuel from tank to truck and consumes that portion of the reservation. Completion records actual delivery, and unreceived fuel remains truck stock. Only an explicit warehouse return moves it back into a tank. In-transit/loaded orders cannot be cancelled until fuel is accounted for.

One invoice is issued per delivery, protected by a unique delivery key. The agreed order price, fee and exchange rate are snapshots. The delivery fee is charged only on the first delivery. Refunds add credits and reduce net paid; the issued total is immutable. Pending payments reserve payable balance until resolved. Unique attempt identifiers prevent duplicate application.

Cross-business events include immutable message IDs, correlation IDs and schema version 1. Order and invoice snapshots have versions to reject stale delivery. The consumer inserts its unique inbox key before business writes and commits both in one transaction. The publisher waits for a broker confirmation; incoming messages are acknowledged only after database commit. Failed deliveries retry then enter the destination dead-letter queue. Realtime notifications are persisted before SignalR dispatch and restricted to the relevant user/customer/warehouse/role.

Neither running application reads the other application's database or calls its HTTP endpoints. The offline legacy migration tool is an installation operation, not a runtime integration.

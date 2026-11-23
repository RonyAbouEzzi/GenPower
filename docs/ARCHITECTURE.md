# Two business systems

```mermaid
flowchart LR
  R[Residents] --> G[GenPower MVC app]
  O[Generator owners and staff] --> G
  G --> GD[(GenPowerDb)]
  G <-->|Durable business events| Q[RabbitMQ topic exchange]
  Q <-->|Durable business events| D[DieselFlow: supplier web host]
  D --> DD[(DieselSupplyDb)]
  C[Direct diesel customers] --> D
  S[Supplier employees and drivers] --> D
```

## Source layout

| Folder | Responsibility |
| --- | --- |
| `src/GenPower` | Resident MVC controllers and views for root routes, plus management controllers, view models and views under `Areas/Management`. The `Services`, `Repositories` and `Data` folders hold business logic and persistence for both sections. |
| `src/DieselFlow` | Supplier MVC controllers, models and views. `Application` holds use cases and their interfaces. `Domain` holds entities and business rules. `Infrastructure` implements persistence, messaging, identity, authentication and forecasting. |
| `src/Shared` | Contracts defines the messages. Messaging publishes and consumes them through RabbitMQ. Documents renders PDFs and spreadsheets. |

Two Identity stores share the GenPower database with distinct table prefixes, cookies and JWT audiences. GenPower implements JWT sessions in `Security/Jwt` and DieselFlow in `Infrastructure/Authentication`. Each app signs and validates sessions using its own key directory. The apps use RabbitMQ when they exchange business data.

GenPower's legacy eight internal events now pass through a durable local dispatcher. Writes remain in the same database transactions as the originating business changes. The existing handlers maintain resident views and notifications without using RabbitMQ. Diesel integration has a separate outbox/inbox and owner-scoped local projections.

DieselFlow keeps its entities, services, persistence and MVC screens within `diesel.adminapp.csproj`. It has its own Identity users, five roles, customer addresses, warehouses, tanks, reservations, trucks, deliveries, invoices, payment ledger, notifications and audit records. GenPower orders identify their customer by `(Source, ExternalOwnerId)`.

## State and money

Approval locks the order and tank before reserving available litres. Loading moves physical fuel from tank to truck and consumes that portion of the reservation. Completion records actual delivery, and unreceived fuel remains truck stock. Only an explicit warehouse return moves it back into a tank. In-transit/loaded orders cannot be cancelled until fuel is accounted for.

One invoice is issued per delivery, protected by a unique delivery key. The agreed order price, fee and exchange rate are snapshots. The delivery fee is charged only on the first delivery. Refunds add credits and reduce net paid; the issued total is immutable. Pending payments reserve payable balance until resolved. Unique attempt identifiers prevent duplicate application.

Cross-business events include immutable message IDs, correlation IDs and schema version 1. Order and invoice snapshots have versions to reject stale delivery. The consumer inserts its unique inbox key before business writes and commits both in one transaction. The publisher waits for a broker confirmation; incoming messages are acknowledged only after database commit. Failed deliveries retry then enter the destination dead-letter queue. Realtime notifications are persisted before SignalR dispatch and restricted to the relevant user/customer/warehouse/role.

Neither running application reads the other application's database or calls its HTTP endpoints. The offline legacy migration tool is an installation operation, not a runtime integration.

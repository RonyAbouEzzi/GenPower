# Four-minute demonstration and explanation guide

## Prepare once

Run both apps and RabbitMQ Management. Sign in to Client as Rami and Admin as administrator in separate browser tabs. Leave Rami without a subscription for the opening request demonstration. Prepare Maya with a 5 A fixed plan, either by her own request and approval or Admin direct assignment. Keep at least 10 A available on the generator. Configure and test Azure OCR with a clear meter photo if you intend to demonstrate the external API live. Use a fresh billing month that has not already been invoiced.

## Presentation

| Time | Show | Explain |
|---|---|---|
| 0:00–0:35 | Architecture diagram; two URLs and two Workbench schemas | Each app owns its database and authentication. Only RabbitMQ carries exchanged information. The shared projects contain contracts and transport code, not shared data. |
| 0:35–1:20 | Rami chooses Metered and its 5 A plan, saves and submits; Admin approves with generator, meter `HAMRA-0001`, and starting reading 1000; Client shows the active plan | Resident choice + approval, local Outbox, durable route, inbox transaction, decision and subscription return, SignalR. Approval reserves capacity atomically. Fixed monthly is the other first-plan choice. |
| 1:20–2:15 | Choose Read from photo, upload the image, verify the resident matched by meter number and previous 1000/new 1100 kWh, confirm, then use Billing → Generate invoices for All to issue the metered invoice and Maya's fixed invoice. Point out Enter manually needs no photo. | The previous value comes from stored history. Human confirmation prevents OCR errors becoming bills. `(1100−1000)×0.35 = 35`. Briefly show Maya's fixed 50 invoice without a reading. |
| 2:15–2:55 | Successful dummy payment; invoice becomes Paid; filtered report and Excel download | No real money. A stable attempt and unique transaction prevent double counting. Admin owns the final ledger; payment result and paid status cross the broker. |
| 2:55–3:40 | Stop Admin, submit another draft request or profile edit from Client, inspect admin.inbox, restart Admin | The queue retains published messages while the consumer is offline. Recovery applies the event and updates the dashboard. If the broker itself is offline, the Outbox retains unsent events. |
| 3:40–4:15 | Tests, message activity, DLQ, concise code locations | Manual ACK follows commit, retry is bounded, poison messages go to a DLQ, duplicate IDs are ignored. |

Avoid reusing an already paid invoice or already confirmed monthly reading when rehearsing. Issued financial records are intentionally immutable. Use another valid period/customer when needed.

## Be able to answer these questions

1. **Why two databases?** Each backend remains independent and reads its own persisted state. There is no distributed database transaction. RabbitMQ makes the two local views converge eventually.
2. **Why an Outbox?** Saving data then sending directly can lose the message if the app crashes between those steps. A transactional outbox saves both intents together; a worker retries publication.
3. **Why not “exactly once”?** A broker acknowledgment or published flag can be lost. We allow redelivery and protect business effects with unique processed-message IDs, transaction IDs, and version checks.
4. **Where is MVC?** Trace a route from a controller to a validated ViewModel, service, repository/EF entities, and Razor view. Views format data; services implement business rules.
5. **Why Database First?** Workbench SQL provides an inspectable schema and constraints. EF reverse engineering maps it into code. Regenerated files are separated from custom partial configuration and business logic.
6. **How is double allocation prevented?** Generator rows are locked inside assignment/decision transactions. Rechecking capacity after obtaining the lock prevents simultaneous approvals exceeding capacity.
7. **Why store invoice inputs?** Prices and plans can change. An issued invoice must retain its original reading, rate, capacity, currency, and total.
8. **What if OCR is wrong?** A photo first identifies the unique meter and assigned resident; staff verifies the match and the new reading. The previous value comes from the database. Unknown/ambiguous meters require correction. Without a key/network, enter the exact meter number on the photo screen, or use manual entry by resident without an image. No reading is fabricated.
9. **What if payment is submitted twice?** Client uses an attempt ID and one successful payment per invoice. Admin has unique ledger identities and validates the invoice before settlement.
10. **Why can collected and billed differ?** Collected uses payment dates in Beirut; billed uses the invoice month. A payment can settle an older invoice.

## Code to open during questions

- `src/GenPower/Services/ResidentService.cs` handles resident registration and profile updates.
- `src/GenPower/Services/Management/SubscriptionService.cs` handles subscription assignments and decisions.
- `src/GenPower/Services/Management/BillingRules.cs` defines the fixed and metered billing formulas.
- `src/GenPower/Services/Management/MeterReadingService.cs` validates and confirms readings.
- `GenPower.Messaging/HostedServices/InboxConsumer.cs`: retries and acknowledgment placement.
- `src/GenPower/Messaging/EfMessageStore.cs` records processed message IDs in the same transaction as each update.
- `src/GenPower/Integrations/Management/AzureMeterOcrService.cs` calls the OCR service and parses its response.
- `GenPower.Contracts/Messages.cs`: eight message records.

Read these files and explain them in your own words. The assignment explicitly gives substantial weight to that understanding.

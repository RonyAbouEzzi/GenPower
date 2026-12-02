# GenPower and DieselFlow · Five-minute demo

Record one test diesel order from placement to payment. Keep the order reference visible when switching between the two apps. The most important clip shows the order waiting in RabbitMQ while DieselFlow is stopped and appearing in DieselFlow once it starts again.

## Before recording

- **Use test data.** Choose **200 L** for the example. In GenPower, prepare a demo warehouse with a saved delivery pin and at least 200 L of free tank space after reservations for open orders.
- **Prepare DieselFlow.** Publish a diesel price with a dispatch location before recording and check that GenPower's **Order diesel** page shows a delivery estimate. Check **Warehouses** for a supplier tank with at least 200 L available. Add an active **Delivery driver** under **Employees** and an active empty truck with at least 200 L of capacity under **Fleet & scheduling**.
- **Prepare Stripe in GenPower.** Use the existing Stripe test key and application URL. Rehearse on Stripe's hosted payment page with a [Stripe test card](https://docs.stripe.com/testing#cards).
- **Open your tabs.** Sign in as the GenPower warehouse owner, a DieselFlow Admin or Manager, and the assigned DieselFlow driver. Use a separate browser profile or InPrivate window for the driver. Open [RabbitMQ Management](http://localhost:15673/) and select **Queues and Streams → diesel.inbox**. Check that **Ready** is zero before the demo.
- **Run the web apps separately for the offline test.** The combined VS Code launch profile stops both apps together. With both web hosts stopped, run `dotnet build GenPower.sln -m:1` once. Then run the two commands below in separate terminals. This lets you stop only DieselFlow with Ctrl+C and rerun its command to restart it. Keep MySQL and RabbitMQ running.

**GenPower** · `http://localhost:5101`

```powershell
dotnet run --no-build --project .\src\GenPower\Genpower.clientapp.csproj
```

**DieselFlow** · `http://localhost:5102`

```powershell
dotnet run --no-build --project .\src\DieselFlow\diesel.adminapp.csproj
```

Start recording after signing in. Trim startup and loading pauses in the video. Rehearse with a separate test order so you have enough free tank space and a fresh order for the recording.

## 0:00–0:35 · Introduce both apps

**Show** the [architecture diagram](architecture.svg), then briefly switch to the GenPower and DieselFlow dashboards.

**Say**

> This is GenPower and DieselFlow. GenPower manages generator operations and lets owners order diesel for their warehouses. DieselFlow is the supplier's application for stock, dispatch, invoicing, and reporting. Each app has its own ASP.NET Core MVC backend, login, and MySQL database. Controllers handle the requests, services enforce the business rules, and EF Core stores the data. RabbitMQ is the only connection between the two businesses.

## 0:35–1:55 · Prove the order survives DieselFlow going offline

**Show**

1. Stop only the DieselFlow web host. On the RabbitMQ `diesel.inbox` page, verify **Consumers = 0** and **Ready = 0**.
2. In GenPower, go to **Diesel supply → Order diesel**. Select the demo warehouse, confirm the saved pin and estimate, and click **Send diesel order**. Show the order reference and **Awaiting supplier approval**.
3. Return to RabbitMQ and show **Ready = 1**. Restart DieselFlow and wait for **Consumers = 1** and **Ready = 0**. Open **DieselFlow → Orders** and show the new **Pending** order for the same warehouse and quantity.

**Say**

> I've stopped DieselFlow while GenPower and RabbitMQ are running. When I place the order, GenPower saves it and its outgoing message together in MySQL. A background worker publishes the `DieselOrderPlaced` event. Here you can see one message waiting in `diesel.inbox` while the consumer is offline. When DieselFlow comes back online, it processes the message, saves the pending order, and acknowledges it to RabbitMQ. A duplicate message ID won't create a second order. If RabbitMQ itself is down, the outgoing message waits in GenPower's database outbox until the broker reconnects.

## 1:55–2:40 · Show the return message

**Show** the pending order in DieselFlow. Click its order number, select the supplier tank, and choose **Approve & reserve**. Switch to GenPower and show **Approved** before scheduling. Back in DieselFlow, choose **Schedule delivery**, select the truck and driver, and set a delivery window in UTC.

**Say**

> On the supplier side, I approve the order against available stock. DieselFlow reserves the litres and publishes `DieselOrderApproved` to GenPower. Now the owner sees the approved quantity and status. That completes the RabbitMQ round trip. The apps also use SignalR to update their own screens. I'll assign a truck and driver for the delivery.

## 2:40–3:35 · Complete the test delivery

**Show** the scheduled delivery under **Deliveries**. In the supplier Admin or Manager session, click **Confirm loaded & ready** for the test load. In the assigned driver's session, save **In Transit**, then **Arrived**, then **Delivered** with **200 L** as the actual quantity. Switch to GenPower and show the delivered litres and supplier invoice.

**Say**

> Confirming the load moves the reserved stock from the supplier tank to the truck. The assigned driver records each delivery stage and the litres received at the destination. DieselFlow creates an invoice from the actual delivered quantity. When GenPower processes the delivery event, the fuel is added to the owner's warehouse tanks and the order page shows the updated status.

## 3:35–4:25 · Show payment and one export

**Show** **GenPower → Diesel supply → order → Supplier invoices → Pay with Stripe**. Once DieselFlow reserves the balance, click **Continue to Stripe** and complete the hosted test checkout. Show the **Stripe test card** payment and zero balance in DieselFlow. Open **Reports**, select a date range that includes the test transaction, and open one downloaded PDF.

**Say**

> DieselFlow reserves the invoice balance before I open Stripe Checkout. GenPower verifies the completed test payment with Stripe and publishes the result through RabbitMQ. DieselFlow posts it to the invoice and sends the updated balance back to GenPower. I can also export the supplier's filtered reports to PDF or Excel.

## 4:25–5:00 · Close with security, AI, and failure handling

**Show** a prepared meter-photo review with sample data, then briefly show the [message catalogue](MESSAGE-CATALOGUE.md) or the RabbitMQ queue list. If you already recorded a short access check, show a GenPower resident opening a management URL and being sent to management sign-in.

**Say**

> The apps use separate signed JWT sessions, and the server enforces role and record ownership rules. In GenPower, Azure AI Vision reads meter photos. Staff review the matched meter and the proposed reading before confirming. Both apps validate inputs and log message outcomes. A failed RabbitMQ message gets a limited number of retries, then goes to a dead-letter queue for review.

## Rehearsal checklist

| Test | Pass when |
| --- | --- |
| Separate permissions | A GenPower resident who opens `/Management/Generators` is sent to management sign-in or denied access. The assigned DieselFlow driver can open their delivery and save its progress. |
| Consumer offline and recovery | `diesel.inbox` shows **0 consumers** while DieselFlow is stopped. **Ready** goes from **0 → 1 → 0**, and one matching pending order appears after restart. |
| RabbitMQ return trip | **Approve & reserve** in DieselFlow changes that same GenPower order to **Approved**. The approved litres match. |
| Delivery and payment | Confirming the test delivery creates an invoice. A successful Stripe test payment shows a zero balance on the matched invoice in both apps. Reloading the checkout return page leaves one Stripe payment in the supplier ledger. |
| Reporting and the external API | One filtered report PDF downloads and opens. One clear photo of a meter assigned to a demo subscriber produces a review screen with the matched meter and suggested reading. Rehearse the photo separately and use that screen in the video. |

If a shot takes too long, shorten the navigation and driver status transitions. Keep the queued message, the recovered order, and the approval returning to GenPower in the recording.

## Code to have open for questions

- **How does an order get sent?** [FuelService.PlaceAsync](../src/GenPower/Infrastructure/Fuel/FuelService.cs) saves the order and outgoing event in one transaction. [OutboxDispatcher](../src/Shared/Messaging/HostedServices/OutboxDispatcher.cs) retries publication and waits for the broker's confirmation.
- **What happens on the receiving side?** [InboxConsumer](../src/Shared/Messaging/HostedServices/InboxConsumer.cs) acknowledges after the database write commits. [DieselMessageHandler](../src/DieselFlow/Infrastructure/Messaging/DieselMessageHandler.cs) handles the incoming order. [FuelMessageHandler](../src/GenPower/Infrastructure/Fuel/FuelMessageHandler.cs) applies the supplier's updates in GenPower.
- **Where are the contracts?** [DieselMessages.cs](../src/Shared/Contracts/DieselMessages.cs) defines the shared event types. The [message catalogue](MESSAGE-CATALOGUE.md) lists the directions, exchange, queues, and routing keys.

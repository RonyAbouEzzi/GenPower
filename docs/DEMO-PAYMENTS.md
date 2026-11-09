# Working demonstration checkout

Open an unpaid invoice and choose **Pay online**. The page shows the remaining payable amount and offers Successful, Failed and Cancelled demonstration results. Complete payment to receive a dedicated receipt. This is the assignment's dummy gateway: no real funds or card details are collected.

- Successful: the payment is saved atomically with its outgoing result message. The receipt shows success immediately and confirmation pending until Admin records the ledger entry and returns the paid invoice. It then displays **Payment confirmed. Your invoice is paid.**
- Failed or Cancelled: the result is recorded and a receipt explains that the invoice remains unpaid. Try again creates a fresh attempt.
- Payment history links to receipts. Invoice details link to the successful receipt and hide the payment button while confirmation is pending.
- An already paid invoice redirects to its details. A saved successful payment awaiting confirmation redirects to its receipt instead of offering a second checkout.

Checkout locks the local invoice and checks the stable attempt ID and existing successful-invoice key. Repeated and concurrent successful submissions return the saved payment, without adding another charge. Receipts and invoices enforce resident ownership.

If Admin or RabbitMQ is offline, the payment stays saved and the receipt explicitly says confirmation is pending. Do not submit another payment. When delivery resumes, Admin processes the result once and returns the paid invoice. Existing invoices remain payable after plan replacement or cancellation; the invoice snapshot determines their amount.

Run **Start-Services.cmd** after restarting Windows, then run both MVC apps. A green Live updates indicator confirms the browser's SignalR connection; it does not itself prove RabbitMQ is running. Readiness endpoints include the broker connection.

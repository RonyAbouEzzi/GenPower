# DieselFlow test card checkout

DieselFlow uses hosted Stripe Checkout for USD test card payments on direct DieselFlow invoices. For orders sent through RabbitMQ, open **GenPower → Diesel supply → Supplier invoices** to pay. GenPower's existing Stripe configuration and `/stripe/webhook` endpoint serve this checkout. DieselFlow reserves the balance before GenPower opens Stripe and posts the verified result when it arrives through RabbitMQ.

## Configure on Windows

From the project folder in PowerShell, copy the example if the local settings file does not exist.

```powershell
$stripeLocal = '.\src\DieselFlow\appsettings.Stripe.local.json'
if (-not (Test-Path $stripeLocal)) {
    Copy-Item '.\src\DieselFlow\appsettings.Stripe.local.example.json' $stripeLocal
}
notepad $stripeLocal
```

1. Put the Stripe sandbox secret in `Stripe.SecretKey`. You can use the same `sk_test_` key as GenPower. Keep the file private. Git ignores it and the build excludes it from publishing.
2. Keep `Stripe.PublicBaseUrl` set to DieselFlow’s local origin, usually `http://localhost:5102`. Restart DieselFlow.
3. Open an unpaid direct-order invoice under **Invoices & payments** and select **Pay with Stripe**. On the hosted page, enter `4242 4242 4242 4242`, a future expiry, and any three-digit CVC. The browser returns to the invoice. Check that the balance is zero and the ledger shows **Stripe test card · Success**. For a decline, try `4000 0000 0000 0002` on a separate test invoice. [Stripe test cards](https://docs.stripe.com/testing)

## Forward Stripe events during development

The return URL verifies the Checkout Session with Stripe. Enable webhook delivery as well so DieselFlow can record a confirmed payment or expire a pending attempt when the customer has closed the browser.

```powershell
stripe login
stripe listen --events checkout.session.completed,checkout.session.expired --forward-to localhost:5102/stripe/webhook
```

Copy the signing secret displayed by the listener into DieselFlow's `Stripe.WebhookSecret`. Keep the listener running during the demo. GenPower has its own endpoint at port 5101. If checkout is interrupted, reopen the invoice and choose **Resume or check Stripe checkout**. A pending card attempt reserves that part of the invoice balance until Stripe confirms it or the session expires. Card refunds are outside this test integration.

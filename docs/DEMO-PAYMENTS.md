# Stripe test-card payments

## Local setup

The Client uses Stripe-hosted Checkout through the pinned official Stripe.net SDK. Put a full test secret key beginning with `sk_test_` into `src/Genpower.clientapp/appsettings.Stripe.local.json`, under `Stripe.SecretKey`. Use the supplied `.example.json` for a fresh clone. Keep `Stripe.PublicBaseUrl` set to the Client origin, normally `http://localhost:5101`. This local file is excluded from Git and publishing; no secret belongs in the README or browser. The hosted flow does not need a publishable key.

For the current local installation, the user's private test key has been configured and authenticated against Stripe. Do not copy this key to shared configuration. The integration rejects live keys and live events, so it remains a university test checkout.

## Test the card form

1. Start both apps and RabbitMQ, sign in as a resident, and open an unpaid invoice under **Billing & payments**.
2. Select **Pay online**, then **Continue to Stripe**. The amount comes from the resident's stored invoice and includes its recorded Maintenance charge.
3. On Stripe's page use **4242 4242 4242 4242**, a future expiry such as **12/34**, and a three-digit CVC such as **123**. These are Stripe's published test values; no real funds move. See [Stripe test cards](https://docs.stripe.com/testing).
4. After success, the server retrieves and verifies the Checkout Session before issuing the private receipt. RabbitMQ carries the existing payment-result message to Admin; Admin confirms the ledger and returns the paid invoice snapshot. A resident cannot choose an outcome in a form.

Stripe displays card validation and decline errors. Closing checkout does not mark an invoice paid. Retry reuses the same active session and its idempotency key. A paid invoice, successful payment awaiting billing confirmation, or another resident's invoice cannot start a new payment. Card numbers/CVCs never pass through GenPower or its database.

## Webhooks and recovery

For immediate background notifications, install the [official Stripe CLI](https://docs.stripe.com/stripe-cli), authenticate using `stripe login`, then run:

```text
stripe listen --events checkout.session.completed,checkout.session.expired --forward-to localhost:5101/stripe/webhook
```

Copy the listener's signing secret into `Stripe.WebhookSecret` in the same private local file. This signing secret is different from the API secret. Raw webhook bodies, timestamp tolerance and signatures are verified with Stripe's SDK. Session metadata, resident/invoice IDs, test mode, amount, currency and Stripe's server-retrieved payment status are checked before recording anything. Repeated deliveries and success-page requests produce one successful payment and one outbox result.

The return page also verifies the session. A background reconciler checks pending sessions periodically while Client is running, so a closed browser or delayed/missing webhook can still be recovered. Pending sessions remain unpaid until Stripe confirms them. A failed external call displays a clear message and never fabricates success.

## Verification

68 .NET tests passed with no skips. New tests cover authentic/replayed/tampered signatures, test-only keys, amounts, resident ownership, mismatched amounts and idempotent completion. Isolated two-app HTTP checks successfully created and retrieved a real hosted Checkout Session using the configured test key. Fake form outcomes, fake amounts, unsigned webhooks, and even a signed claim that conflicted with the real unpaid Stripe session were rejected as payment evidence. Manually typing a card in the hosted browser form remains a user test; no claim of that visual test is made.

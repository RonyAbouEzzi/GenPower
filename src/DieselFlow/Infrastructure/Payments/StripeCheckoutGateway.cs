using DieselManagement.Application.Abstractions;
using Stripe;
using Stripe.Checkout;

namespace DieselManagement.Infrastructure.Payments;

public sealed class StripeCheckoutGateway(IConfiguration config) : IStripeCheckoutGateway
{
    public bool Configured => config["Stripe:SecretKey"] is { Length: > 20 } key
        && (key.StartsWith("sk_test_", StringComparison.Ordinal) || key.StartsWith("rk_test_", StringComparison.Ordinal))
        && !key.Any(char.IsWhiteSpace)
        && Uri.TryCreate(config["Stripe:PublicBaseUrl"], UriKind.Absolute, out var url)
        && (url.Scheme == "https" || url.Scheme == "http" && url.IsLoopback)
        && url.UserInfo.Length == 0 && url.Query.Length == 0 && url.Fragment.Length == 0 && url.AbsolutePath == "/";

    public bool WebhooksConfigured => Configured && config["Stripe:WebhookSecret"] is { Length: > 10 } secret
        && secret.StartsWith("whsec_", StringComparison.Ordinal) && !secret.Any(char.IsWhiteSpace);

    public async Task<StripeCheckoutSession> CreateAsync(StripeCheckoutRequest checkout, CancellationToken ct)
    {
        var service = Service();
        var origin = config["Stripe:PublicBaseUrl"]!.TrimEnd('/');
        var invoice = Uri.EscapeDataString(checkout.InvoiceId);
        var attempt = Uri.EscapeDataString(checkout.AttemptId);
        var session = await service.CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            AllowedPaymentMethodTypes = ["card"],
            ClientReferenceId = checkout.AttemptId,
            SuccessUrl = origin + $"/Billing/CheckoutComplete?id={invoice}&attempt={attempt}&sessionId={{CHECKOUT_SESSION_ID}}",
            CancelUrl = origin + $"/Billing/Details/{invoice}",
            Metadata = new() { ["app"] = StripeCheckoutSession.Application, ["invoice_id"] = checkout.InvoiceId },
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = "usd",
                        UnitAmount = StripeCheckoutRequest.UsdCents(checkout.Amount),
                        ProductData = new SessionLineItemPriceDataProductDataOptions { Name = "DieselFlow delivery invoice" }
                    }
                }
            ]
        }, new RequestOptions { IdempotencyKey = "dieselflow-card-" + checkout.AttemptId }, ct);
        return Map(session);
    }

    public async Task<StripeCheckoutSession> ReadAsync(string sessionId, CancellationToken ct)
    {
        if (!StripeCheckoutSession.IsTestId(sessionId))
            throw new RuleException("Invalid Stripe test checkout reference.");
        return Map(await Service().GetAsync(sessionId, cancellationToken: ct));
    }

    public async Task<StripeCheckoutSession?> FindAsync(string attemptId, DateTime from, DateTime through, CancellationToken ct)
    {
        var options = new SessionListOptions
        {
            Created = new DateRangeOptions { GreaterThanOrEqual = from, LessThanOrEqual = through },
            Limit = 100
        };
        await foreach (var session in Service().ListAutoPagingAsync(options, cancellationToken: ct))
            if (session.ClientReferenceId == attemptId && session.Metadata?.GetValueOrDefault("app") == StripeCheckoutSession.Application)
                return Map(session);
        return null;
    }

    public StripeCheckoutEvent? VerifyWebhook(string body, string signature)
    {
        if (!WebhooksConfigured)
            throw new RuleException("Stripe webhooks are unavailable.");
        var notification = EventUtility.ConstructEvent(body, signature, config["Stripe:WebhookSecret"],
            tolerance: 300, throwOnApiVersionMismatch: false);
        if (notification.Livemode)
            throw new RuleException("Only Stripe test events are accepted.");
        if (notification.Type is not ("checkout.session.completed" or "checkout.session.expired"))
            return null;
        if (notification.Data?.Object is not Session session)
            throw new RuleException("Invalid Stripe checkout event.");
        if (session.Metadata?.GetValueOrDefault("app") != StripeCheckoutSession.Application)
            return null;
        if (!Guid.TryParse(session.ClientReferenceId, out _) || !StripeCheckoutSession.IsTestId(session.Id) || session.Livemode)
            throw new RuleException("Invalid Stripe test checkout event.");
        return new(session.ClientReferenceId, session.Id);
    }

    private SessionService Service()
    {
        if (!Configured)
            throw new RuleException("Stripe test checkout is unavailable.");
        return new SessionService(new StripeClient(config["Stripe:SecretKey"]));
    }

    private static StripeCheckoutSession Map(Session session) => new(session.Id, session.ClientReferenceId ?? "",
        session.Metadata?.GetValueOrDefault("invoice_id") ?? "", session.Metadata?.GetValueOrDefault("app") ?? "",
        session.AmountTotal ?? 0, session.Currency ?? "", session.Mode ?? "", session.Status ?? "",
        session.PaymentStatus ?? "", session.PaymentIntentId, session.Url, session.Livemode);
}

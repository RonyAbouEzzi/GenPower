using DieselManagement.Application.Abstractions;

namespace DieselManagement.Application.Services;

public sealed class StripeCheckoutService(IDieselRepository repository, BillingService billing, IStripeCheckoutGateway gateway)
{
    private static readonly TimeSpan CreationWindow = TimeSpan.FromHours(20);
    private static readonly TimeSpan RecoveryBuffer = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ProviderTimeout = TimeSpan.FromSeconds(25);

    public bool Configured => gateway.Configured;

    public async Task<(string AttemptId, StripeCheckoutSession Session)> StartAsync(Actor actor, string invoiceId, CancellationToken ct)
    {
        if (!Configured)
            throw new RuleException("Stripe test checkout is unavailable.");
        var payment = await billing.ReserveStripeAsync(actor, invoiceId, ct);
        var created = DateTime.SpecifyKind(payment.CreatedAt, DateTimeKind.Utc);
        var latestCreation = created + CreationWindow;
        using var providerCall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        providerCall.CancelAfter(ProviderTimeout);

        // Reuse the same idempotency key within Stripe's retention window. After it closes, only look up the old attempt.
        StripeCheckoutSession? session;
        if (DateTime.UtcNow < latestCreation)
        {
            session = await gateway.CreateAsync(new(payment.AttemptId, invoiceId, payment.Amount), providerCall.Token);
            Verify(payment, session);
            // Idempotent creation can return the original response after a session has been paid or expired.
            session = await gateway.ReadAsync(session.Id, providerCall.Token);
        }
        else
        {
            if (DateTime.UtcNow < latestCreation + RecoveryBuffer)
                throw new RuleException("The previous checkout is being verified. Try again in a few minutes.");
            session = await gateway.FindAsync(payment.AttemptId, created - RecoveryBuffer, latestCreation + RecoveryBuffer, providerCall.Token);
            if (session is null)
            {
                await billing.FinishStripeAsync(payment, null, ct);
                throw new RuleException("The previous checkout is closed. You can start another checkout.");
            }
        }

        Verify(payment, session);
        if (session.Status == "open" && (!Uri.TryCreate(session.Url, UriKind.Absolute, out var url)
            || url.Scheme != "https" || url.Host != "checkout.stripe.com" || !url.IsDefaultPort || url.UserInfo.Length != 0))
            throw new RuleException("Stripe returned an invalid checkout address. Please try again.");
        return (payment.AttemptId, session);
    }

    public async Task<string?> RefreshAsync(string attempt, string sessionId, string? invoiceId, Actor? actor, CancellationToken ct)
    {
        if (!Guid.TryParse(attempt, out _) || !StripeCheckoutSession.IsTestId(sessionId))
            throw new RuleException("Invalid Stripe test checkout reference.");
        var payment = await repository.FirstAsync(repository.Query<Payment>()
            .Where(p => p.AttemptId == attempt && p.Method == BillingService.StripeMethod && p.Kind == "Payment"), ct);
        if (payment is null || invoiceId is not null && payment.InvoiceId != invoiceId)
            return null;
        if (actor is { } viewer)
            Access.Customer(viewer, payment.CustomerId);

        using var providerCall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        providerCall.CancelAfter(ProviderTimeout);
        var session = await gateway.ReadAsync(sessionId, providerCall.Token);
        Verify(payment, session);
        if (session.Status == "complete" && session.PaymentStatus == "paid")
        {
            if (session.PaymentIntent is not { Length: > 3 and <= 255 } intent || !intent.StartsWith("pi_", StringComparison.Ordinal))
                throw new RuleException("Stripe has not supplied a confirmed payment reference yet.");
            return await billing.FinishStripeAsync(payment, intent, ct);
        }
        if (session.Status == "expired" && session.PaymentStatus == "unpaid")
            return await billing.FinishStripeAsync(payment, null, ct);
        return payment.Outcome;
    }

    private static void Verify(Payment payment, StripeCheckoutSession session)
    {
        if (session.LiveMode || !StripeCheckoutSession.IsTestId(session.Id) || session.App != StripeCheckoutSession.Application
            || session.AttemptId != payment.AttemptId || session.InvoiceId != payment.InvoiceId || session.Mode != "payment"
            || session.Currency != "usd" || session.Amount != StripeCheckoutRequest.UsdCents(payment.Amount))
            throw new RuleException("The Stripe checkout details do not match this invoice.");
    }
}

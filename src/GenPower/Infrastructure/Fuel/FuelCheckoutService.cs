using GenPower.Client.Integrations;
using GenPower.Client.Services;
using GenPower.Contracts;
using Microsoft.EntityFrameworkCore;
using BusinessRuleException = GenPower.Admin.Services.BusinessRuleException;

namespace GenPower.Admin.Fuel;

public sealed class FuelCheckoutService(FuelDbContext db, FuelService fuel, IPaymentGateway gateway)
{
    public const string Method = "Stripe test card";
    public bool Configured => gateway.Configured;

    public async Task<string?> StartAsync(string orderId, string invoiceId, CancellationToken ct)
    {
        if (!Configured)
            throw new BusinessRuleException("Configure the GenPower Stripe test key and application URL to pay by card.");

        FuelPayment payment;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var invoice = await LockInvoiceAsync(invoiceId, ct);
            if (invoice.OrderId != orderId || !await fuel.Orders.AnyAsync(o => o.Id == orderId, ct))
                throw new BusinessRuleException("Invoice not found for your account.");

            var pending = await db.Payments.Where(p => p.InvoiceId == invoice.Id &&
                (p.Outcome == "Reserving" || p.Outcome == "Ready" || p.Outcome == "Queued" ||
                 p.Outcome == "Pending" || p.Outcome == "Review" || p.Method == Method && p.Outcome == "Success"))
                .ToListAsync(ct);
            var active = pending.SingleOrDefault(p => p.Method == Method);
            if (active is null)
            {
                if (pending.Count != 0)
                    throw new BusinessRuleException("Wait for the supplier to confirm the pending payment.");
                StripePaymentGateway.Cents(invoice.Balance, "USD");
                payment = new FuelPayment
                {
                    InvoiceId = invoice.Id, OwnerId = invoice.OwnerId, Amount = invoice.Balance,
                    Method = Method, Outcome = "Reserving", RequestedOutcome = "Pending",
                    Note = "Waiting for DieselFlow to reserve the invoice balance."
                };
                db.Payments.Add(payment);
                Publish(invoice, payment, "Pending");
            }
            else
            {
                payment = active;
                if (payment.Outcome == "Ready")
                    payment.CheckoutStartedAt ??= DateTime.UtcNow;
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        if (payment.Outcome != "Ready")
            return null;
        if (payment.ProviderSessionId is null && payment.CheckoutStartedAt < DateTime.UtcNow.AddHours(-23))
            throw new BusinessRuleException("The earlier checkout is being verified. Check back shortly.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        var session = payment.ProviderSessionId is null
            ? await gateway.CreateAsync(new(payment.Id, payment.InvoiceId, payment.OwnerId, payment.Amount, "USD", IsFuelInvoice: true), timeout.Token)
            : await gateway.ReadAsync(payment.ProviderSessionId, timeout.Token);
        var outcome = await ApplyAsync(payment, session, ct);
        if (outcome != "Ready")
            return null;
        if (session.Status != "open" || !Uri.TryCreate(session.Url, UriKind.Absolute, out var url) ||
            url.Scheme != "https" || url.Host != "checkout.stripe.com" || url.UserInfo.Length != 0)
            throw new BusinessRuleException("Stripe is verifying this checkout. Check the invoice again shortly.");
        return session.Url;
    }

    public async Task<string?> OwnedOrderAsync(string checkoutId, CancellationToken ct) =>
        await (from payment in db.Payments
               join invoice in db.Invoices on payment.InvoiceId equals invoice.Id
               join order in fuel.Orders on invoice.OrderId equals order.Id
               where payment.Id == checkoutId && payment.Method == Method
               select order.Id).SingleOrDefaultAsync(ct);

    public Task<bool> HasAttemptAsync(string checkoutId, CancellationToken ct) =>
        db.Payments.AnyAsync(p => p.Id == checkoutId && p.Method == Method, ct);

    public async Task<string> RefreshAsync(string checkoutId, string sessionId, CancellationToken ct)
    {
        var payment = await AttemptAsync(checkoutId, ct);
        if ((payment.ProviderSessionId is not null && payment.ProviderSessionId != sessionId) ||
            payment.CheckoutStartedAt is null)
            throw new BusinessRuleException("Stripe checkout does not match this payment.");
        return await ApplyAsync(payment, await gateway.ReadAsync(sessionId, ct), ct);
    }

    public Task<List<string>> ReconciliationIdsAsync(CancellationToken ct)
    {
        var cutoff = CardCheckoutService.RecoveryCutoff(DateTime.UtcNow);
        return db.Payments.Where(p => p.Method == Method && p.Outcome == "Ready" &&
                (p.ProviderSessionId != null || (p.CheckoutStartedAt ?? p.CreatedAt) <= cutoff))
            .OrderBy(p => p.CreatedAt).Select(p => p.Id).ToListAsync(ct);
    }

    public async Task ReconcileAsync(string checkoutId, CancellationToken ct)
    {
        var payment = await AttemptAsync(checkoutId, ct);
        if (payment.Outcome != "Ready")
            return;
        if (payment.ProviderSessionId is { } sessionId)
        {
            await RefreshAsync(checkoutId, sessionId, ct);
            return;
        }

        CardSession? session = null;
        if (payment.CheckoutStartedAt is DateTime started)
        {
            var utc = DateTime.SpecifyKind(started, DateTimeKind.Utc);
            session = await gateway.FindAsync(payment.Id, utc.AddMinutes(-5), utc.AddHours(24), ct);
        }
        await ApplyAsync(payment, session, ct);
    }

    private async Task<string> ApplyAsync(FuelPayment snapshot, CardSession? session, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var invoice = await LockInvoiceAsync(snapshot.InvoiceId, ct);
        var payment = (await db.Payments.FromSqlInterpolated(
            $"SELECT * FROM fuel_payments WHERE Id={snapshot.Id} FOR UPDATE").ToListAsync(ct)).Single();
        await db.Entry(payment).ReloadAsync(ct);

        if (session is not null &&
            (session.LiveMode || !session.Id.StartsWith("cs_test_", StringComparison.Ordinal) || session.Id.Length > 255 ||
             session.Reference != payment.Id || session.InvoiceId != payment.InvoiceId || session.CustomerId != payment.OwnerId ||
             session.Amount != StripePaymentGateway.Cents(payment.Amount, "USD") ||
             !string.Equals(session.Currency, "USD", StringComparison.OrdinalIgnoreCase) ||
             payment.ProviderSessionId is not null && payment.ProviderSessionId != session.Id))
            throw new BusinessRuleException("Stripe payment details do not match this invoice.");

        if (payment.Outcome == "Ready")
        {
            if (session is not null)
            {
                payment.ProviderSessionId = session.Id;
                if (session.Status == "complete" && session.PaymentStatus == "paid")
                {
                    if (string.IsNullOrWhiteSpace(session.PaymentIntent))
                        throw new BusinessRuleException("Stripe has not supplied a confirmed payment reference yet.");
                    QueueResult(invoice, payment, "Success", "Stripe confirmed the payment. Waiting for DieselFlow to post it.");
                }
                else if (session.Status == "expired")
                    QueueResult(invoice, payment, "Failed", "Stripe checkout expired. Waiting for DieselFlow to release the balance.");
            }
            else if (payment.ProviderSessionId is null && payment.CheckoutStartedAt == snapshot.CheckoutStartedAt &&
                (payment.CheckoutStartedAt ?? payment.CreatedAt) <= CardCheckoutService.RecoveryCutoff(DateTime.UtcNow))
            {
                QueueResult(invoice, payment, "Failed", "The unused checkout closed. Waiting for DieselFlow to release the balance.");
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return payment.Outcome;
    }

    private async Task<FuelPayment> AttemptAsync(string id, CancellationToken ct) =>
        await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && p.Method == Method, ct)
        ?? throw new BusinessRuleException("Checkout not found.");

    private async Task<FuelInvoice> LockInvoiceAsync(string id, CancellationToken ct) =>
        (await db.Invoices.FromSqlInterpolated($"SELECT * FROM fuel_invoices WHERE Id={id} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Invoice not found.");

    private void QueueResult(FuelInvoice invoice, FuelPayment payment, string outcome, string note)
    {
        payment.Outcome = "Queued";
        payment.RequestedOutcome = outcome;
        payment.Note = note;
        Publish(invoice, payment, outcome);
    }

    private void Publish(FuelInvoice invoice, FuelPayment payment, string outcome) =>
        fuel.Publish(new DieselPaymentRecorded(invoice.OrderId, payment.OwnerId, invoice.Id, payment.Id,
            payment.Amount, Method, DateTime.UtcNow, outcome));
}

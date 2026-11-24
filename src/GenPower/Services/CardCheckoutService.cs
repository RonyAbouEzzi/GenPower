using GenPower.Client.Data;
using GenPower.Client.Integrations;
using GenPower.Client.Models.Entities;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Services;

public sealed class CardCheckoutService(ClientDbContext db, IPaymentGateway gateway, IOutbox outbox)
{
    private static readonly TimeSpan CreationWindow = TimeSpan.FromHours(23);
    private static readonly TimeSpan ProviderTimeout = TimeSpan.FromSeconds(30);
    public bool Configured => gateway.Configured;
    public async Task<CardCheckout> StartAsync(string customerId, string invoiceId, CancellationToken ct)
    {
        if (!gateway.Configured)
            throw new BusinessRuleException("Card payments are not configured yet. Ask Admin to configure Stripe test payments locally.");
        CardCheckout checkout;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var invoice = (await db.InvoiceCopies.FromSqlInterpolated($"SELECT * FROM invoice_copies WHERE Id={invoiceId} AND CustomerId={customerId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Invoice not found.");
            if (invoice.Status == "Paid" || invoice.Total <= invoice.PaidAmount || await db.PaymentAttempts.AnyAsync(p => p.SuccessfulInvoiceId == invoice.Id, ct))
                throw new BusinessRuleException("This invoice is already paid or awaiting billing confirmation.");
            StripePaymentGateway.Cents(invoice.Total - invoice.PaidAmount, invoice.Currency);
            checkout = await db.CardCheckouts.SingleOrDefaultAsync(p => p.ActiveInvoiceId == invoice.Id, ct) ?? new CardCheckout { Id = Guid.NewGuid().ToString(), InvoiceId = invoice.Id, CustomerId = customerId, Amount = invoice.Total - invoice.PaidAmount, Currency = invoice.Currency, ActiveInvoiceId = invoice.Id, CreatedAt = DateTime.UtcNow };
            if (db.Entry(checkout).State == EntityState.Detached)
                db.CardCheckouts.Add(checkout);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        // The persisted ID is the Stripe idempotency key. Network failure never creates an untracked second session.
        if (checkout.ProviderSessionId is null && checkout.CreatedAt < DateTime.UtcNow - CreationWindow)
            throw new BusinessRuleException("An earlier checkout is being verified. Try again after verification.");
        using var providerCall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        providerCall.CancelAfter(ProviderTimeout);
        var session = checkout.ProviderSessionId is null
            ? await gateway.CreateAsync(new(checkout.Id, checkout.InvoiceId, checkout.CustomerId, checkout.Amount, checkout.Currency), providerCall.Token)
            : await gateway.ReadAsync(checkout.ProviderSessionId, providerCall.Token);
        checkout = await ApplyAsync(checkout.Id, session, customerId, ct);
        if (checkout.Status == "Paid")
            return checkout;
        if (checkout.Status == "Expired")
            throw new BusinessRuleException("The earlier checkout expired. Press Pay again to start a new session.");
        if (session.Status == "complete")
            throw new BusinessRuleException("Stripe is still confirming this payment. Check the invoice again shortly.");
        if (!Uri.TryCreate(session.Url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "checkout.stripe.com")
            throw new BusinessRuleException("Stripe returned an invalid checkout address. Please try again.");
        checkout.CheckoutUrl = session.Url;
        return checkout;
    }
    internal static DateTime RecoveryCutoff(DateTime utcNow) => utcNow.AddHours(-24);

    public async Task ReconcileAsync(string id, CancellationToken ct)
    {
        var checkout = await db.CardCheckouts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && c.ActiveInvoiceId != null, ct);
        if (checkout is null)
            return;
        if (checkout.ProviderSessionId is { } providerId)
        {
            await RefreshAsync(id, providerId, null, ct);
            return;
        }
        if (checkout.Status != "Creating" || checkout.CreatedAt > RecoveryCutoff(DateTime.UtcNow))
            return;

        // Include clock skew and in-flight calls made just before the creation window closed.
        var createdAt = DateTime.SpecifyKind(checkout.CreatedAt, DateTimeKind.Utc);
        var session = await gateway.FindAsync(id, createdAt.AddMinutes(-5), createdAt.AddHours(24), ct);
        if (session is not null)
        {
            await ApplyAsync(id, session, null, ct);
            return;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.SqlQuery<int>($"SELECT 1 AS Value FROM invoice_copies WHERE Id={checkout.InvoiceId} FOR UPDATE").ToListAsync(ct);
        await db.CardCheckouts.Where(c => c.Id == id && c.Status == "Creating" && c.ActiveInvoiceId != null && c.ProviderSessionId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, "Expired").SetProperty(c => c.ActiveInvoiceId, (string?)null), ct);
        await tx.CommitAsync(ct);
    }
    public async Task<CardCheckout> RefreshAsync(string id, string sessionId, string? customerId, CancellationToken ct)
    {
        var checkout = await db.CardCheckouts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && (customerId == null || p.CustomerId == customerId), ct) ?? throw new BusinessRuleException("Checkout not found.");
        if (checkout.ProviderSessionId is not null && checkout.ProviderSessionId != sessionId)
            throw new BusinessRuleException("Checkout does not match this payment.");
        return await ApplyAsync(id, await gateway.ReadAsync(sessionId, ct), customerId, ct);
    }
    private async Task<CardCheckout> ApplyAsync(string id, CardSession session, string? customerId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var info = await db.CardCheckouts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && (customerId == null || p.CustomerId == customerId), ct) ?? throw new BusinessRuleException("Checkout not found.");
        var invoice = (await db.InvoiceCopies.FromSqlInterpolated($"SELECT * FROM invoice_copies WHERE Id={info.InvoiceId} FOR UPDATE").ToListAsync(ct)).Single();
        await db.Entry(invoice).ReloadAsync(ct);
        var checkout = (await db.CardCheckouts.FromSqlInterpolated($"SELECT * FROM card_checkouts WHERE Id={id} FOR UPDATE").ToListAsync(ct)).Single();
        await db.Entry(checkout).ReloadAsync(ct);
        if (session.LiveMode || session.Id.Length > 255 || !session.Id.StartsWith("cs_test_", StringComparison.Ordinal) || session.Reference != id || session.InvoiceId != checkout.InvoiceId || session.CustomerId != checkout.CustomerId || session.Amount != StripePaymentGateway.Cents(checkout.Amount, checkout.Currency) || !string.Equals(session.Currency, checkout.Currency, StringComparison.OrdinalIgnoreCase) || checkout.ProviderSessionId is not null && checkout.ProviderSessionId != session.Id)
            throw new BusinessRuleException("Stripe payment details do not match this invoice. No payment was recorded.");
        if (checkout.Status == "Paid" || checkout.Status == "Expired" && (session.Status != "complete" || session.PaymentStatus != "paid"))
        {
            await tx.CommitAsync(ct);
            return checkout;
        }
        checkout.ProviderSessionId = session.Id;
        checkout.CheckoutUrl = session.Url;
        if (session.Status == "complete" && session.PaymentStatus == "paid")
        {
            if (string.IsNullOrWhiteSpace(session.PaymentIntent) || session.PaymentIntent.Length > 80)
                throw new BusinessRuleException("Stripe has not supplied a confirmed payment reference yet.");
            var paid = await db.PaymentAttempts.SingleOrDefaultAsync(p => p.SuccessfulInvoiceId == invoice.Id, ct);
            if (paid is not null && paid.Id != id)
                throw new BusinessRuleException("A payment was already recorded for this invoice. Contact Admin before paying again.");
            if (paid is null)
            {
                if (invoice.Status == "Paid" || invoice.Total - invoice.PaidAmount != checkout.Amount)
                    throw new BusinessRuleException("The invoice balance changed. Contact Admin to review this checkout.");
                var payment = new PaymentAttempt { Id = id, InvoiceId = invoice.Id, CustomerId = checkout.CustomerId, TransactionId = session.PaymentIntent, Amount = checkout.Amount, Currency = checkout.Currency, Outcome = "Succeeded", SuccessfulInvoiceId = invoice.Id, CreatedAt = DateTime.UtcNow };
                db.PaymentAttempts.Add(payment);
                outbox.Add(new PaymentResultRecorded(payment.Id, payment.TransactionId, payment.InvoiceId, payment.CustomerId, payment.Amount, payment.Currency, payment.Outcome, payment.CreatedAt));
            }
            checkout.Status = "Paid";
            checkout.ActiveInvoiceId = null;
        }
        else if (session.Status == "expired")
        {
            checkout.Status = "Expired";
            checkout.ActiveInvoiceId = null;
        }
        else
            checkout.Status = "Ready";
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return checkout;
    }
}

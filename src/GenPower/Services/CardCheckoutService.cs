using GenPower.Client.Data;
using GenPower.Client.Integrations;
using GenPower.Client.Models.Entities;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Services;

public sealed class CardCheckoutService(ClientDbContext db, IPaymentGateway gateway, IOutbox outbox)
{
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
        if (checkout.ProviderSessionId is null && checkout.CreatedAt < DateTime.UtcNow.AddHours(-23))
            throw new BusinessRuleException("An earlier checkout needs review. Contact Admin before starting another payment.");
        var session = checkout.ProviderSessionId is null ? await gateway.CreateAsync(new(checkout.Id, checkout.InvoiceId, checkout.CustomerId, checkout.Amount, checkout.Currency), ct) : await gateway.ReadAsync(checkout.ProviderSessionId, ct);
        await ApplyAsync(checkout.Id, session, customerId, ct);
        if (session.Status == "expired")
            throw new BusinessRuleException("The earlier checkout expired. Press Pay again to start a new session.");
        if (session.Status == "complete")
            return checkout;
        if (!Uri.TryCreate(session.Url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "checkout.stripe.com")
            throw new BusinessRuleException("Stripe returned an invalid checkout address. Please try again.");
        checkout.CheckoutUrl = session.Url;
        return checkout;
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
        var checkout = (await db.CardCheckouts.FromSqlInterpolated($"SELECT * FROM card_checkouts WHERE Id={id} FOR UPDATE").ToListAsync(ct)).Single();
        await db.Entry(checkout).ReloadAsync(ct);
        if (session.LiveMode || session.Id.Length > 255 || !session.Id.StartsWith("cs_test_", StringComparison.Ordinal) || session.Reference != id || session.InvoiceId != checkout.InvoiceId || session.CustomerId != checkout.CustomerId || session.Amount != StripePaymentGateway.Cents(checkout.Amount, checkout.Currency) || !string.Equals(session.Currency, checkout.Currency, StringComparison.OrdinalIgnoreCase) || checkout.ProviderSessionId is not null && checkout.ProviderSessionId != session.Id)
            throw new BusinessRuleException("Stripe payment details do not match this invoice. No payment was recorded.");
        if (checkout.Status == "Paid")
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

using GenPower.Admin.Data;
using GenPower.Admin.Messaging;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Admin.Services;

public sealed class CollectorService(AdminDbContext db, IAdminRepository repo, [FromKeyedServices("Management")] IOutbox outbox)
{
    public async Task<string> MarkPhotoCollectedAsync(string subscriptionId, string period, string actor, CancellationToken ct)
    {
        RequireCollector(actor);
        BillingRules.ValidatePeriod(period);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var subscription = await repo.LockSubscriptionAsync(subscriptionId, ct);
        if (subscription.ManagerId is not string managerId || subscription.Status != "Active" || subscription.BillingType != "Metered" ||
            !await db.Meters.AnyAsync(m => m.SubscriptionId == subscription.Id, ct))
            throw new BusinessRuleException("Choose an active subscriber with an assigned meter.");

        if (!await db.CollectorMeterVisits.AnyAsync(v => v.SubscriptionId == subscription.Id && v.Period == period && v.ManagerId == managerId, ct))
        {
            db.CollectorMeterVisits.Add(new()
            {
                SubscriptionId = subscription.Id, Period = period, ManagerId = managerId, CollectorId = actor, CollectedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return managerId;
    }

    public async Task<Invoice> RecordCashAsync(string invoiceId, long version, string actor, bool cashReceived, CancellationToken ct)
    {
        RequireCollector(actor);
        if (!cashReceived)
            throw new BusinessRuleException("Confirm that you received the full balance in cash.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var invoice = (await db.Invoices.FromSqlInterpolated($"SELECT * FROM invoices WHERE Id={invoiceId} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Invoice not found for your assigned areas.");
        if (invoice.Status != "Issued" || invoice.PaidAmount >= invoice.Total)
            throw new BusinessRuleException("This invoice has no balance to collect.");
        if (invoice.Version != version)
            throw new BusinessRuleException("The invoice changed. Review the current balance before collecting.");

        // Checkout uses this same lock before creating a Stripe session or saving a successful payment.
        await db.Database.SqlQuery<int>($"SELECT 1 AS Value FROM invoice_copies WHERE Id={invoiceId} FOR UPDATE").ToListAsync(ct);
        var activeCheckout = await db.Database.SqlQuery<int>($"""
            SELECT 1 AS Value FROM card_checkouts WHERE ActiveInvoiceId={invoiceId} FOR UPDATE
            """).ToListAsync(ct);
        var successfulPayment = await db.Database.SqlQuery<int>($"""
            SELECT 1 AS Value FROM payment_attempts WHERE SuccessfulInvoiceId={invoiceId} FOR UPDATE
            """).ToListAsync(ct);
        if (activeCheckout.Count > 0 || successfulPayment.Count > 0)
            throw new BusinessRuleException("This invoice has an active or completed online payment. Check its payment status before accepting cash.");
        if (!await db.Subscriptions.AnyAsync(s => s.Id == invoice.SubscriptionId, ct))
            throw new BusinessRuleException("This subscriber is no longer in your assigned areas.");

        var paymentId = Guid.NewGuid().ToString();
        var reference = InvoicePaymentMethods.CashReference(paymentId);
        var amount = invoice.Total - invoice.PaidAmount;
        var now = DateTime.UtcNow;
        // The resident payment history and its unique successful-invoice key share the same database transaction.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO payment_attempts (Id, InvoiceId, CustomerId, TransactionId, Amount, Currency, Outcome, SuccessfulInvoiceId, CreatedAt)
            VALUES ({paymentId},{invoice.Id},{invoice.CustomerId},{reference},{amount},{invoice.Currency},'Succeeded',{invoice.Id},{now})
            """, ct);
        db.PaymentLedgers.Add(new()
        {
            Id = reference, PaymentAttemptId = paymentId, InvoiceId = invoice.Id, CustomerId = invoice.CustomerId,
            Amount = amount, Currency = invoice.Currency, Outcome = "Succeeded", OccurredAt = now
        });
        invoice.PaidAmount = invoice.Total;
        invoice.Status = "Paid";
        invoice.Version++;
        outbox.Add(SnapshotFactory.Invoice(invoice));
        db.AuditLogs.Add(new()
        {
            Actor = actor, Action = "CashPaymentRecorded", EntityId = invoice.Id,
            Detail = $"{reference}: {amount:N2} {invoice.Currency}", CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return invoice;
    }

    private void RequireCollector(string actor)
    {
        if (!db.IsCollector || db.CurrentCollectorId != actor)
            throw new BusinessRuleException("Sign in with the assigned collector account.");
    }
}

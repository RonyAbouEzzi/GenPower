using GenPower.Client.Data;
using GenPower.Client.Models.Entities;
using GenPower.Contracts;
using GenPower.Documents;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Client.Services;

public sealed class InvoiceDocumentService(ClientDbContext db)
{
    // Only called after the controller has retrieved an invoice within the caller's scope.
    public async Task<InvoiceDocument> CreateAsync(InvoiceCopy invoice, CancellationToken ct)
    {
        var customer = await db.CustomerProfiles.AsNoTracking().SingleOrDefaultAsync(c => c.Id == invoice.CustomerId, ct);
        var subscription = await db.SubscriptionCopies.AsNoTracking().SingleOrDefaultAsync(s => s.Id == invoice.SubscriptionId && s.CustomerId == invoice.CustomerId, ct);
        var generator = subscription is null ? null : await db.GeneratorCopies.AsNoTracking().SingleOrDefaultAsync(g => g.Id == subscription.GeneratorId, ct);
        var payment = invoice.PaidAmount > 0 ? await db.PaymentAttempts.AsNoTracking()
            .Where(p => p.SuccessfulInvoiceId == invoice.Id && p.CustomerId == invoice.CustomerId)
            .Select(p => p.TransactionId).SingleOrDefaultAsync(ct) : null;
        return new InvoiceDocument
        {
            Id = invoice.Id, Period = invoice.Period,
            CustomerName = customer?.FullName ?? "Resident",
            Address = customer?.Address, Phone = customer?.Phone,
            GeneratorName = generator?.Name ?? subscription?.GeneratorName, GeneratorLocation = generator?.Location, ManagerName = generator?.ManagerName,
            PlanName = invoice.PlanName, BillingType = invoice.BillingType, Amps = invoice.Amps,
            MeterNumber = invoice.MeterNumber, PreviousReading = invoice.PreviousReading,
            CurrentReading = invoice.CurrentReading, Consumption = invoice.Consumption,
            UnitPrice = invoice.UnitPrice, FixedAmount = invoice.FixedAmount, Maintenance = invoice.Maintenance,
            Total = invoice.Total, PaidAmount = invoice.PaidAmount, Currency = invoice.Currency,
            Status = invoice.Status, IssuedAt = invoice.IssuedAt, DueDate = invoice.DueDate,
            PaymentMethod = payment is null ? null : InvoicePaymentMethods.FromReference(payment)
        };
    }
}

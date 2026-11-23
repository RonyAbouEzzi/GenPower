using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.Messaging;
using GenPower.Admin.ViewModels;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed class InvoiceService(AdminDbContext db, IAdminRepository repo, [FromKeyedServices("Management")] IOutbox outbox,
    IConfiguration configuration, MonthlyPricingService pricing)
{
    public async Task<string> IssueAsync(IssueInvoiceViewModel m, string actor, CancellationToken ct)
    {
        await pricing.EnsureMonthAsync(m.Period, ct);
        return (await IssueOneAsync(m.SubscriptionId, m.Period, actor, false, ct)).Id!;
    }
    public async Task<InvoiceBatchResult> GenerateAsync(InvoiceFilterViewModel m, string actor, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(m.Period);
        if (m.BillingType is not ("All" or "Fixed" or "Metered"))
            throw new BusinessRuleException("Choose All, Fixed, or Metered.");
        var customerId = string.IsNullOrWhiteSpace(m.CustomerId) ? null : m.CustomerId;
        if (customerId is not null && !await db.Customers.AnyAsync(c => c.Id == customerId, ct))
            throw new BusinessRuleException("Resident not found.");
        await pricing.EnsureMonthAsync(m.Period, ct);
        var ids = await db.Subscriptions.AsNoTracking().Where(s => (customerId == null || s.CustomerId == customerId)
            && (m.BillingType == "All" || s.BillingType == m.BillingType)).OrderBy(s => s.Id).Select(s => s.Id).ToListAsync(ct);
        var generated = 0;
        var issued = 0;
        var awaiting = 0;
        var inactive = 0;
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            var result = await IssueOneAsync(id, m.Period, actor, true, ct);
            switch (result.Outcome)
            {
                case "Generated":
                    generated++;
                    break;
                case "Existing":
                    issued++;
                    break;
                case "AwaitingReading":
                    awaiting++;
                    break;
                case "Inactive":
                    inactive++;
                    break;
            }
        }
        return new(generated, issued, awaiting, inactive);
    }
    private async Task<(string Outcome, string? Id)> IssueOneAsync(string subscriptionId, string period, string actor, bool skip, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(period);
        var info = await db.Subscriptions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == subscriptionId, ct)
            ?? throw new BusinessRuleException("Subscription not found.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Shared lock order: plan, subscription, meter. Corrections also lock subscription before meter.
        var plan = await pricing.LockPlanAsync(info.PlanId, ct);
        var s = await repo.LockSubscriptionAsync(subscriptionId, ct);
        await db.Entry(s).ReloadAsync(ct);
        if (s.PlanId != plan.Id)
            throw new BusinessRuleException("This subscription changed. Run invoice generation again.");
        var existing = await db.Invoices.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(i => i.CustomerId == s.CustomerId && i.Period == period, ct);
        if (existing is not null)
        {
            if (!skip)
                throw new BusinessRuleException("This resident already has an invoice for that month.");
            return ("Existing", existing.Id);
        }
        if (s.Status != "Active")
        {
            if (!skip)
                throw new BusinessRuleException("Only active subscriptions can be billed.");
            return ("Inactive", null);
        }
        Meter? meter = null;
        MeterReading? reading = null;
        if (s.BillingType == "Metered")
        {
            var meterId = await db.Meters.Where(m => m.SubscriptionId == s.Id).Select(m => m.Id).SingleAsync(ct);
            meter = await repo.LockMeterAsync(meterId, ct);
            // A locking read sees a correction committed while this transaction waited for the subscription.
            reading = (await db.MeterReadings.FromSqlInterpolated($"SELECT * FROM meter_readings WHERE MeterId={meter.Id} AND Period={period} AND Status='Confirmed' FOR UPDATE")
                .AsNoTracking().ToListAsync(ct)).SingleOrDefault();
            if (reading is null)
            {
                if (!skip)
                    throw new BusinessRuleException("Confirm this meter's reading for the selected month first.");
                return ("AwaitingReading", null);
            }
        }
        var price = await pricing.GetOrCreateAsync(plan, period, ct);
        if (price.BillingType != s.BillingType)
            throw new BusinessRuleException("The saved monthly price does not match this subscription's billing option.");
        var invoice = new Invoice
        {
            Id = Guid.NewGuid().ToString(),
            SubscriptionId = s.Id,
            CustomerId = s.CustomerId,
            ManagerId = s.ManagerId,
            CustomerName = (await db.Customers.FindAsync([s.CustomerId], ct))?.FullName,
            GeneratorId = s.GeneratorId,
            Period = period,
            BillingType = s.BillingType,
            PlanName = plan.Name,
            Amps = s.Amps,
            PaidAmount = 0,
            Status = "Issued",
            Currency = configuration["Billing:Currency"] ?? "USD",
            IssuedAt = DateTime.UtcNow,
            DueDate = DateTime.UtcNow.AddDays(15),
            Version = 1
        };
        if (reading is not null)
        {
            invoice.MeterId = meter!.Id;
            invoice.MeterNumber = meter.MeterNumber;
            invoice.PreviousReading = reading.PreviousValue;
            invoice.CurrentReading = reading.Value;
            invoice.Consumption = reading.Value - reading.PreviousValue!.Value;
            invoice.UnitPrice = price.PricePerKwh;
            invoice.Total = BillingRules.Metered(reading.PreviousValue.Value, reading.Value, price.PricePerKwh!.Value);
        }
        else
        {
            invoice.FixedAmount = price.FixedMonthlyAmount;
            invoice.Total = BillingRules.Fixed(price.FixedMonthlyAmount!.Value);
        }
        invoice.Maintenance = price.Maintenance;
        invoice.Total = BillingRules.WithMaintenance(invoice.Total, invoice.Maintenance);
        if (invoice.Total == 0)
            invoice.Status = "Paid";
        db.Invoices.Add(invoice);
        outbox.Add(SnapshotFactory.Invoice(invoice));
        db.AuditLogs.Add(new()
        {
            Actor = actor,
            Action = "InvoiceIssued",
            EntityId = invoice.Id,
            Detail = $"{period}: {invoice.Total} {invoice.Currency}; saved monthly price",
            CreatedAt = DateTime.UtcNow
        });
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return ("Generated", invoice.Id);
    }
}

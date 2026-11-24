using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Messaging;

public sealed class AdminMessageHandler(AdminDbContext db, [FromKeyedServices("Management")] IOutbox outbox) : IMessageHandler
{
    public async Task HandleAsync(MessageEnvelope e, CancellationToken ct)
    {
        switch (e.MessageType)
        {
            case nameof(CustomerProfileUpdated):
                {
                    var m = e.Read<CustomerProfileUpdated>();
                    if (string.IsNullOrWhiteSpace(m.CustomerId) || string.IsNullOrWhiteSpace(m.FullName) || m.FullName.Length > 120)
                        throw new PermanentMessageException("Invalid customer profile.");
                    var row = await db.Customers.FindAsync([m.CustomerId], ct);
                    if (row is not null && row.Version >= m.Version)
                        return;
                    if (row is null)
                    {
                        row = new Customer { Id = m.CustomerId };
                        db.Customers.Add(row);
                    }
                    row.FullName = m.FullName;
                    row.Email = m.Email;
                    row.Phone = m.Phone;
                    row.Address = m.Address;
                    row.AreaId = m.AreaId;
                    if (m.Latitude is not null || m.Longitude is not null)
                    {
                        if (!Geography.ValidPoint(m.Latitude, m.Longitude))
                            throw new PermanentMessageException("Invalid service location.");
                        if (Geography.ValidPoint(row.Latitude, row.Longitude) && !Geography.SamePoint(row.Latitude, row.Longitude, m.Latitude, m.Longitude)
                            && await db.Subscriptions.AnyAsync(s => s.CustomerId == m.CustomerId && s.Status == "Active", ct))
                            throw new PermanentMessageException("An active connection's location cannot change.");
                        row.Latitude = Geography.Normalize(m.Latitude!.Value);
                        row.Longitude = Geography.Normalize(m.Longitude!.Value);
                    }
                    row.Version = m.Version;
                    db.AuditLogs.Add(new AuditLog
                    {
                        Actor = m.CustomerId, Action = nameof(CustomerProfileUpdated), EntityId = m.CustomerId,
                        Detail = "Resident profile updated.", CreatedAt = DateTime.UtcNow
                    });
                    break;
                }
            case nameof(PlanChangeRequested):
                {
                    var m = e.Read<PlanChangeRequested>();
                    if (await db.PlanChangeRequests.AnyAsync(x => x.Id == m.RequestId, ct))
                        return;
                    if (m.Reason?.Length > 500 || m.Action is not ("Subscribe" or "Change" or "Cancel"))
                        throw new PermanentMessageException("Invalid request action or message.");
                    var action = m.SubscriptionId is null ? "Subscribe" : m.Action;
                    if (m.Action == "Cancel" && m.SubscriptionId is null)
                        throw new PermanentMessageException("Cancellation requires a subscription.");
                    if (!await db.Customers.AnyAsync(x => x.Id == m.CustomerId, ct))
                        throw new InvalidOperationException("Customer profile has not arrived yet.");
                    if (m.SubscriptionId is not null)
                    {
                        var s = await db.Subscriptions.FindAsync([m.SubscriptionId], ct) ?? throw new PermanentMessageException("Unknown subscription.");
                        if (s.CustomerId != m.CustomerId)
                            throw new PermanentMessageException("Request owner mismatch.");
                    }
                    var customer = await db.Customers.FindAsync([m.CustomerId], ct) ?? throw new InvalidOperationException("Resident profile has not arrived.");
                    var existing = m.SubscriptionId is null ? null : await db.Subscriptions.FindAsync([m.SubscriptionId], ct);
                    var generatorId = m.GeneratorId ?? (existing?.Status == "Active" ? existing.GeneratorId : null);
                    Generator? generator = generatorId is null ? null : await db.Generators.FindAsync([generatorId], ct);
                    var plan = await db.Plans.FindAsync([m.RequestedPlanId], ct) ?? throw new PermanentMessageException("Unknown plan.");
                    if (existing?.Status == "Active" && generatorId != existing.GeneratorId)
                        throw new PermanentMessageException("Cancel the active plan before applying to another generator.");
                    if (generator is not null && generator.ManagerId != plan.ManagerId)
                        throw new PermanentMessageException("Generator and plan owner mismatch.");
                    db.PlanChangeRequests.Add(new PlanChangeRequest
                    {
                        Id = m.RequestId,
                        CustomerId = m.CustomerId,
                        SubscriptionId = m.SubscriptionId,
                        RequestedPlanId = m.RequestedPlanId,
                        GeneratorId = generatorId,
                        ManagerId = generator?.ManagerId ?? existing?.ManagerId ?? plan.ManagerId,
                        CustomerName = customer.FullName,
                        Action = action,
                        Reason = m.Reason ?? "",
                        Status = "Pending",
                        SubmittedAt = m.SubmittedAt,
                        Version = 1
                    });
                    break;
                }
            case nameof(PaymentResultRecorded):
                {
                    var m = e.Read<PaymentResultRecorded>();
                    var existing = await db.PaymentLedgers.SingleOrDefaultAsync(x => x.Id == m.TransactionId || x.PaymentAttemptId == m.PaymentAttemptId, ct);
                    if (existing is not null)
                    {
                        if (existing.InvoiceId != m.InvoiceId || existing.CustomerId != m.CustomerId || existing.Amount != m.Amount || existing.Currency != m.Currency || existing.Outcome != m.Outcome)
                            throw new PermanentMessageException("Conflicting duplicate payment result.");
                        return;
                    }
                    var invoice = (await db.Invoices.FromSqlInterpolated($"SELECT * FROM invoices WHERE Id={m.InvoiceId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault() ?? throw new PermanentMessageException("Unknown invoice.");
                    if (invoice.CustomerId != m.CustomerId || invoice.Currency != m.Currency || m.Amount <= 0 || m.Amount > invoice.Total
                        || m.Outcome is not ("Succeeded" or "Failed" or "Cancelled"))
                        throw new PermanentMessageException("Payment does not match invoice owner, amount, currency or outcome.");
                    if (m.Outcome == "Succeeded" && (invoice.Status != "Issued" || m.Amount != invoice.Total - invoice.PaidAmount))
                        throw new PermanentMessageException("Payment does not match the invoice's current balance.");
                    db.PaymentLedgers.Add(new PaymentLedger { Id = m.TransactionId, PaymentAttemptId = m.PaymentAttemptId, InvoiceId = m.InvoiceId, CustomerId = m.CustomerId, Amount = m.Amount, Currency = m.Currency, Outcome = m.Outcome, OccurredAt = m.OccurredAt });
                    db.AuditLogs.Add(new AuditLog
                    {
                        Actor = m.CustomerId, Action = nameof(PaymentResultRecorded), EntityId = invoice.Id,
                        Detail = $"Payment {m.Outcome}.", CreatedAt = DateTime.UtcNow
                    });
                    if (m.Outcome == "Succeeded")
                    {
                        invoice.PaidAmount += m.Amount;
                        invoice.Status = "Paid";
                        invoice.Version++;
                        outbox.Add(SnapshotFactory.Invoice(invoice), e.CorrelationId);
                    }
                    break;
                }
            default:
                throw new PermanentMessageException("Unsupported Admin message.");
        }
    }
}

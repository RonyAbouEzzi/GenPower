using GenPower.Admin.Data;
using GenPower.Admin.Hubs;
using GenPower.Admin.Models.Entities;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Messaging;

public sealed class EfMessageStore(AdminDbContext db, IMessageHandler handler, IHubContext<UpdatesHub> hub,
    ILogger<EfMessageStore> logger) : IMessageStore
{
    public async Task<IReadOnlyList<PendingMessage>> GetPendingAsync(CancellationToken ct) => await db.OutboxMessages
        .AsNoTracking().Where(x => x.PublishedAt == null).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Take(20)
        .Select(x => new PendingMessage(x.Id, x.MessageType, x.RoutingKey, x.Payload)).ToListAsync(ct);
    public async Task PublishedAsync(string id, CancellationToken ct)
    {
        var row = await db.OutboxMessages.FindAsync([id], ct) ?? throw new InvalidOperationException("Outbox row missing.");
        row.PublishedAt = DateTime.UtcNow;
        row.LastError = null;
        row.Attempts++;
        db.MessageLogs.Add(Log(id, row.MessageType, "Outgoing", "Published", null));
        await db.SaveChangesAsync(ct);
    }
    public async Task PublishFailedAsync(string id, string error, CancellationToken ct)
    {
        var row = await db.OutboxMessages.FindAsync([id], ct);
        if (row is null)
            return;
        row.Attempts++;
        row.LastError = Trim(error);
        db.MessageLogs.Add(Log(id, row.MessageType, "Outgoing", "Failed", error));
        await db.SaveChangesAsync(ct);
    }
    public async Task ProcessAsync(MessageEnvelope envelope, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.ProcessedMessages.AnyAsync(x => x.Id == envelope.MessageId, ct))
        {
            db.MessageLogs.Add(Log(envelope.MessageId, envelope.MessageType, "Incoming", "Duplicate", null));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return;
        }
        // Insert the unique inbox key before business writes. A concurrent duplicate cannot commit twice.
        db.ProcessedMessages.Add(new ProcessedMessage { Id = envelope.MessageId, MessageType = envelope.MessageType, ProcessedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        await handler.HandleAsync(envelope, ct);
        db.MessageLogs.Add(Log(envelope.MessageId, envelope.MessageType, "Incoming", "Processed", null));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        // Notification failure must never roll back or reapply a committed business operation.
        try
        {
            await hub.Clients.Group("admins").SendAsync("dataChanged", envelope.MessageType, ct);
            string? customer = null;
            string? owner = null;
            if (envelope.MessageType == nameof(PlanChangeRequested))
            {
                var id = envelope.Read<PlanChangeRequested>().RequestId;
                owner = await db.PlanChangeRequests.Where(r => r.Id == id).Select(r => r.ManagerId).SingleOrDefaultAsync(ct);
            }
            else if (envelope.MessageType == nameof(PaymentResultRecorded))
            {
                var id = envelope.Read<PaymentResultRecorded>().InvoiceId;
                owner = await db.Invoices.Where(i => i.Id == id).Select(i => i.ManagerId).SingleOrDefaultAsync(ct);
            }
            else if (envelope.MessageType == nameof(CustomerProfileUpdated))
                customer = envelope.Read<CustomerProfileUpdated>().CustomerId;
            var owners = customer is null ? new List<string?> { owner } : await db.Subscriptions.Where(s => s.CustomerId == customer).Select(s => s.ManagerId).Concat(db.PlanChangeRequests.Where(r => r.CustomerId == customer && r.Status == "Pending").Select(r => r.ManagerId)).Distinct().ToListAsync(ct);
            foreach (var id in owners.Where(x => x is not null).Distinct())
                await hub.Clients.Group("manager:" + id).SendAsync("dataChanged", envelope.MessageType, ct);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Realtime notification failed after commit; clients reload on reconnect"); }
    }
    public async Task LogAsync(string? id, string type, string direction, string status, string? detail, CancellationToken ct)
    {
        db.MessageLogs.Add(Log(id, type, direction, status, detail));
        await db.SaveChangesAsync(ct);
    }
    private static MessageLog Log(string? id, string type, string direction, string status, string? detail) => new()
    {
        MessageId = id,
        MessageType = type,
        Direction = direction,
        Status = status,
        Detail = Trim(detail),
        CreatedAt = DateTime.UtcNow
    };
    private static string? Trim(string? value) => value is null ? null : value[..Math.Min(value.Length, 950)];
}

using System.Data;
using DieselManagement.Domain.Entities;
using DieselManagement.Infrastructure.Data;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace DieselManagement.Infrastructure.Messaging;
public sealed class DieselMessageStore(DieselDbContext db,IMessageHandler handler):IMessageStore
{
    public async Task<IReadOnlyList<PendingMessage>> GetPendingAsync(CancellationToken ct)=>await db.Set<OutboxMessage>().AsNoTracking().Where(o=>o.PublishedAt==null).OrderBy(o=>o.CreatedAt).ThenBy(o=>o.Id).Take(20).Select(o=>new PendingMessage(o.Id,o.MessageType,o.RoutingKey,o.Payload)).ToListAsync(ct);
    public async Task PublishedAsync(string id,CancellationToken ct){var o=await db.Set<OutboxMessage>().FindAsync([id],ct)??throw new InvalidOperationException("Outbox missing.");o.PublishedAt=DateTime.UtcNow;o.Attempts++;o.LastError=null;await LogAsync(id,o.MessageType,"Outgoing","Published",null,ct);}
    public async Task PublishFailedAsync(string id,string error,CancellationToken ct){var o=await db.Set<OutboxMessage>().FindAsync([id],ct);if(o is null)return;o.Attempts++;o.LastError=Trim(error);await LogAsync(id,o.MessageType,"Outgoing","Failed",error,ct);}
    public async Task ProcessAsync(MessageEnvelope e,CancellationToken ct)
    {
        // Re-read the pending balance after obtaining the invoice lock, even if the inbox was read first.
        await using var tx = e.MessageType == nameof(DieselPaymentRecorded)
            ? await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct)
            : await db.Database.BeginTransactionAsync(ct);
        if(await db.Set<ProcessedMessage>().AnyAsync(p=>p.Id==e.MessageId,ct)){await LogAsync(e.MessageId,e.MessageType,"Incoming","Duplicate",null,ct);await tx.CommitAsync(ct);return;}
        db.Add(new ProcessedMessage{Id=e.MessageId,MessageType=e.MessageType});await db.SaveChangesAsync(ct);
        await handler.HandleAsync(e,ct);await LogAsync(e.MessageId,e.MessageType,"Incoming","Processed",null,ct);await tx.CommitAsync(ct);
    }
    public async Task LogAsync(string? id,string type,string direction,string status,string? detail,CancellationToken ct){db.Add(new MessageLog{MessageId=id,MessageType=type,Direction=direction,Status=status,Detail=Trim(detail)});if(status is "Failed" or "DeadLettered")db.Add(new AuditLog{ActorId="RabbitMQ",Action="Message "+status,EntityId=id??"",Detail=Trim(detail)??type});await db.SaveChangesAsync(ct);}
    private static string? Trim(string? s)=>s is null?null:s[..Math.Min(950,s.Length)];
}

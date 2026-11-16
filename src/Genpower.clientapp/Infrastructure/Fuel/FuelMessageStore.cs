using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using GenPower.Admin.Hubs;
namespace GenPower.Admin.Fuel;
public sealed class FuelMessageStore(FuelDbContext db,FuelMessageHandler handler,IHubContext<UpdatesHub> hub,ILogger<FuelMessageStore> logger):IMessageStore
{
    public async Task<IReadOnlyList<PendingMessage>> GetPendingAsync(CancellationToken ct)=>await db.Outbox.AsNoTracking().Where(o=>o.PublishedAt==null).OrderBy(o=>o.CreatedAt).ThenBy(o=>o.Id).Take(20).Select(o=>new PendingMessage(o.Id,o.MessageType,o.RoutingKey,o.Payload)).ToListAsync(ct);
    public async Task PublishedAsync(string id,CancellationToken ct){var o=await db.Outbox.FindAsync([id],ct)??throw new InvalidOperationException("Outbox missing.");o.PublishedAt=DateTime.UtcNow;o.Attempts++;o.LastError=null;await LogAsync(id,o.MessageType,"Outgoing","Published",null,ct);}
    public async Task PublishFailedAsync(string id,string error,CancellationToken ct){var o=await db.Outbox.FindAsync([id],ct);if(o is null)return;o.Attempts++;o.LastError=Trim(error);await LogAsync(id,o.MessageType,"Outgoing","Failed",error,ct);}
    public async Task ProcessAsync(MessageEnvelope e,CancellationToken ct){await using var tx=await db.Database.BeginTransactionAsync(ct);if(await db.Inbox.AnyAsync(i=>i.Id==e.MessageId,ct)){await LogAsync(e.MessageId,e.MessageType,"Incoming","Duplicate",null,ct);await tx.CommitAsync(ct);return;}db.Inbox.Add(new FuelInbox{Id=e.MessageId,MessageType=e.MessageType});await db.SaveChangesAsync(ct);await handler.HandleAsync(e,ct);await LogAsync(e.MessageId,e.MessageType,"Incoming","Processed",null,ct);await tx.CommitAsync(ct);try{if(e.Payload.TryGetProperty("generatorOwnerId",out var owner)){await hub.Clients.Groups("admins","manager:"+owner.GetString()).SendAsync("dataChanged",e.MessageType,ct);}else await hub.Clients.All.SendAsync("dataChanged",e.MessageType,ct);}catch(Exception ex){logger.LogWarning(ex,"Supplier notification failed after commit");}}
    public async Task LogAsync(string? id,string type,string direction,string status,string? detail,CancellationToken ct){db.Logs.Add(new FuelLog{MessageId=id,MessageType=type,Direction=direction,Status=status,Detail=Trim(detail)});await db.SaveChangesAsync(ct);}
    private static string? Trim(string? s)=>s is null?null:s[..Math.Min(s.Length,950)];
}

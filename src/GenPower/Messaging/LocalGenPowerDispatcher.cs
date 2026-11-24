using System.Text.Json;
using GenPower.Contracts;
using GenPower.Client.Data;
using GenPower.Client.Models.Entities;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
using ResidentStore = GenPower.Client.Messaging.EfMessageStore;
using ManagementStore = GenPower.Admin.Messaging.EfMessageStore;

namespace GenPower.Client.Messaging;

// Resident and operations workflows now run in one host/database. These local,
// transactional events never enter the cross-business RabbitMQ queues.
public sealed class LocalGenPowerDispatcher(IServiceScopeFactory scopes, ILogger<LocalGenPowerDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ClientDbContext>();
                var now = DateTime.UtcNow;
                var messages = await db.OutboxMessages.AsNoTracking().Where(x => x.PublishedAt == null && x.DeadLetteredAt == null &&
                        (x.NextAttemptAt == null || x.NextAttemptAt <= now))
                    .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Take(30).ToListAsync(stoppingToken);
                foreach (var message in messages)
                {
                    await using var operation = scopes.CreateAsyncScope();
                    var services = operation.ServiceProvider;
                    var fromResident = message.RoutingKey.StartsWith("client.", StringComparison.Ordinal);
                    var destination = fromResident ? (IMessageStore)services.GetRequiredService<ManagementStore>() : services.GetRequiredService<ResidentStore>();
                    Exception? failure = null;
                    try
                    {
                        var envelope = JsonSerializer.Deserialize<MessageEnvelope>(message.Payload, MessageEnvelope.Json)
                            ?? throw new JsonException("Empty local event.");
                        envelope.Validate();
                        if (envelope.MessageId != message.Id || envelope.MessageType != message.MessageType ||
                            MessageRoutes.For(envelope.MessageType) != message.RoutingKey ||
                            !(fromResident || message.RoutingKey.StartsWith("admin.", StringComparison.Ordinal)))
                            throw new PermanentMessageException("Local event does not match its outbox record.");
                        await destination.ProcessAsync(envelope, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        failure = ex;
                        logger.LogWarning(ex, "Local GenPower event {EventId} failed", message.Id);
                    }
                    await RecordResultAsync(db, message, fromResident, failure, stoppingToken);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning(ex, "Local GenPower projection worker will retry"); }
            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }

    private static async Task RecordResultAsync(ClientDbContext db, OutboxMessage message, bool fromResident, Exception? failure, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var permanent = failure is PermanentMessageException or JsonException;
        var nextAttempt = failure is not null && !permanent
            ? now.AddSeconds(Math.Min(300, 2 << Math.Min(message.Attempts, 8)))
            : (DateTime?)null;
        var detail = failure?.Message;
        if (detail?.Length > 950)
            detail = detail[..950];

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pending = db.OutboxMessages.Where(x => x.Id == message.Id && x.PublishedAt == null);
        if (failure is not null)
            pending = pending.Where(x => x.DeadLetteredAt == null && x.Attempts == message.Attempts);
        var updated = await pending.ExecuteUpdateAsync(set => set
            .SetProperty(x => x.Attempts, x => x.Attempts + 1)
            .SetProperty(x => x.PublishedAt, failure == null ? now : (DateTime?)null)
            .SetProperty(x => x.NextAttemptAt, nextAttempt)
            .SetProperty(x => x.DeadLetteredAt, permanent ? now : (DateTime?)null)
            .SetProperty(x => x.LastError, detail), ct);
        if (updated != 0)
        {
            var status = failure is null ? "Published" : permanent ? "DeadLettered" : "Failed";
            if (fromResident)
            {
                db.MessageLogs.Add(new MessageLog
                {
                    MessageId = message.Id, MessageType = message.MessageType, Direction = "Outgoing",
                    Status = status, Detail = detail, CreatedAt = now
                });
                await db.SaveChangesAsync(ct);
            }
            else
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO management_message_logs (MessageId, MessageType, Direction, Status, Detail, CreatedAt)
                    VALUES ({message.Id}, {message.MessageType}, 'Outgoing', {status}, {detail}, {now})
                    """, ct);
            }
        }
        await tx.CommitAsync(ct);
    }
}

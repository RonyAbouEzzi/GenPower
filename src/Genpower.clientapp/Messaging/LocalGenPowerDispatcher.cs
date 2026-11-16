using GenPower.Contracts;
using GenPower.Client.Data;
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
                var messages = await db.OutboxMessages.AsNoTracking().Where(x => x.PublishedAt == null && x.Attempts < 4)
                    .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Take(30).ToListAsync(stoppingToken);
                foreach (var message in messages)
                {
                    await using var operation = scopes.CreateAsyncScope();
                    var services = operation.ServiceProvider;
                    var fromResident = message.RoutingKey.StartsWith("client.", StringComparison.Ordinal);
                    var source = fromResident ? (GenPower.Messaging.Abstractions.IMessageStore)services.GetRequiredService<ResidentStore>() : services.GetRequiredService<ManagementStore>();
                    var destination = fromResident ? (GenPower.Messaging.Abstractions.IMessageStore)services.GetRequiredService<ManagementStore>() : services.GetRequiredService<ResidentStore>();
                    try
                    {
                        var envelope = System.Text.Json.JsonSerializer.Deserialize<MessageEnvelope>(message.Payload, MessageEnvelope.Json)
                            ?? throw new InvalidOperationException("Empty local event.");
                        envelope.Validate();
                        await destination.ProcessAsync(envelope, stoppingToken);
                        await source.PublishedAsync(message.Id, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        await source.PublishFailedAsync(message.Id, ex.Message, stoppingToken);
                        logger.LogWarning(ex, "Local GenPower event {EventId} will be reviewed or retried", message.Id);
                    }
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning(ex, "Local GenPower projection worker will retry"); }
            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }
}

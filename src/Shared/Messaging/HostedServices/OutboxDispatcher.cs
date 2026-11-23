using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using GenPower.Messaging.Configuration;
using GenPower.Messaging.Transport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
namespace GenPower.Messaging.HostedServices;

public sealed class OutboxDispatcher(IServiceScopeFactory scopes, RabbitConnection broker, IOptions<RabbitOptions> options,
    ILogger<OutboxDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<IMessageStore>();
                foreach (var message in await store.GetPendingAsync(stoppingToken))
                {
                    try
                    {
                        await broker.PublishAsync(MessageRoutes.Exchange, message.RoutingKey, message.Payload,
                            message.Id, message.MessageType, null, stoppingToken);
                        await store.PublishedAsync(message.Id, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        await store.PublishFailedAsync(message.Id, ex.Message, stoppingToken);
                        logger.LogWarning("Publication delayed for {MessageId}: {Error}", message.Id, ex.Message);
                        break; // Preserve order and avoid hammering an unavailable broker.
                    }
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning(ex, "Outbox will retry"); }
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }
}

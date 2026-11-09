using System.Text;
using System.Text.Json;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using GenPower.Messaging.Configuration;
using GenPower.Messaging.Transport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
namespace GenPower.Messaging.HostedServices;

public sealed class InboxConsumer(IServiceScopeFactory scopes, RabbitConnection broker, IOptions<RabbitOptions> options,
    ILogger<InboxConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var channel = await broker.OpenChannelAsync(false, stoppingToken);
                await channel.BasicQosAsync(0, 1, false, stoppingToken);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    // Copy while the RabbitMQ memory buffer is valid.
                    var raw = Encoding.UTF8.GetString(delivery.Body.Span);
                    try
                    {
                        await ProcessDeliveryAsync(channel, delivery, raw, stoppingToken);
                    }
                    catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError(ex, "Delivery retained after transport failure");
                        await channel.CloseAsync(stoppingToken); // Unacknowledged delivery is requeued.
                    }
                };
                await channel.BasicConsumeAsync(options.Value.Inbox, false, consumer, stoppingToken);
                while (channel.IsOpen && !stoppingToken.IsCancellationRequested)
                    await Task.Delay(1000, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested) { logger.LogWarning(ex, "Consumer reconnecting"); }
            if (!stoppingToken.IsCancellationRequested)
                await Task.Delay(5000, stoppingToken);
        }
    }
    private async Task ProcessDeliveryAsync(IChannel channel, BasicDeliverEventArgs delivery, string raw, CancellationToken ct)
    {
        MessageEnvelope? envelope = null;
        Exception? failure = null;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                if (raw.Length > 262144)
                    throw new PermanentMessageException("Message exceeds 256 KB limit.");
                envelope = JsonSerializer.Deserialize<MessageEnvelope>(raw, MessageEnvelope.Json) ?? throw new JsonException("Empty envelope.");
                envelope.Validate();
                if (!MessageRoutes.For(envelope.MessageType).StartsWith(options.Value.IncomingPrefix, StringComparison.Ordinal))
                    throw new PermanentMessageException("Message belongs to the other application's inbox.");
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IMessageStore>().ProcessAsync(envelope, ct);
                await channel.BasicAckAsync(delivery.DeliveryTag, false, ct);
                return;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                failure = ex;
                await LogFailureAsync(envelope, attempt < 3 ? "Retry" : "Failed", ex.Message, ct);
                if (ex is JsonException or PermanentMessageException)
                    break;
                if (attempt < 3)
                    await Task.Delay(TimeSpan.FromSeconds(new[] { 1, 5, 15 }[attempt]), ct);
            }
        }
        await broker.PublishAsync(MessageRoutes.DeadLetterExchange, options.Value.FailureKey, raw,
            envelope?.MessageId ?? delivery.BasicProperties.MessageId, envelope?.MessageType ?? "InvalidMessage", failure?.Message, ct);
        await LogFailureAsync(envelope, "DeadLettered", failure?.Message ?? "Unknown failure", ct);
        await channel.BasicAckAsync(delivery.DeliveryTag, false, ct);
    }
    private async Task LogFailureAsync(MessageEnvelope? e, string status, string detail, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IMessageStore>().LogAsync(e?.MessageId, e?.MessageType ?? "InvalidMessage", "Incoming", status, detail, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogWarning(ex, "Message logging unavailable; delivery remains recoverable"); }
    }
}

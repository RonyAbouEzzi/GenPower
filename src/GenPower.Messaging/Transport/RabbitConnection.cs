using System.Text;
using GenPower.Contracts;
using GenPower.Messaging.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace GenPower.Messaging.Transport;

/// <summary>A connection per app. Publications are serialized on a confirm-enabled channel.</summary>
public sealed class RabbitConnection(IOptions<RabbitOptions> options, ILogger<RabbitConnection> logger) : IAsyncDisposable
{
    private readonly SemaphoreSlim connectionLock = new(1, 1);
    private readonly SemaphoreSlim publishLock = new(1, 1);
    private IConnection? connection;
    private IChannel? publisher;
    public bool IsConnected => connection?.IsOpen == true;
    public async Task<IChannel> OpenChannelAsync(bool confirms, CancellationToken ct)
    {
        await connectionLock.WaitAsync(ct);
        try
        {
            if (connection?.IsOpen != true)
            {
                if (connection is not null)
                    await connection.DisposeAsync();
                var o = options.Value;
                var factory = new ConnectionFactory
                {
                    HostName = o.HostName,
                    Port = o.Port,
                    UserName = o.UserName,
                    Password = o.Password,
                    VirtualHost = o.VirtualHost,
                    AutomaticRecoveryEnabled = true,
                    NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
                    ConsumerDispatchConcurrency = 1,
                    ClientProvidedName = $"GenPower.{o.AppName}"
                };
                connection = await factory.CreateConnectionAsync(ct);
                logger.LogInformation("Connected {Application} to RabbitMQ", o.AppName);
            }
            var channel = await connection.CreateChannelAsync(new CreateChannelOptions(
                publisherConfirmationsEnabled: confirms, publisherConfirmationTrackingEnabled: confirms), ct);
            await DeclareTopologyAsync(channel, ct);
            return channel;
        }
        finally { connectionLock.Release(); }
    }
    public static async Task DeclareTopologyAsync(IChannel channel, CancellationToken ct)
    {
        await channel.ExchangeDeclareAsync(MessageRoutes.Exchange, ExchangeType.Topic, true, false, cancellationToken: ct);
        await channel.ExchangeDeclareAsync(MessageRoutes.DeadLetterExchange, ExchangeType.Direct, true, false, cancellationToken: ct);
        foreach (var name in new[] { "genpower", "diesel" })
        {
            var arguments = new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = MessageRoutes.DeadLetterExchange,
                ["x-dead-letter-routing-key"] = $"{name}.failed"
            };
            await channel.QueueDeclareAsync($"{name}.inbox", true, false, false, arguments, cancellationToken: ct);
            await channel.QueueBindAsync($"{name}.inbox", MessageRoutes.Exchange, name == "genpower" ? "diesel.#" : "genpower.#", cancellationToken: ct);
            await channel.QueueDeclareAsync($"{name}.dlq", true, false, false, cancellationToken: ct);
            await channel.QueueBindAsync($"{name}.dlq", MessageRoutes.DeadLetterExchange, $"{name}.failed", cancellationToken: ct);
        }
    }
    public async Task PublishAsync(string exchange, string routingKey, string body, string? messageId, string type,
        string? error, CancellationToken ct)
    {
        await publishLock.WaitAsync(ct);
        try
        {
            if (publisher?.IsOpen != true)
            {
                if (publisher is not null)
                    await publisher.DisposeAsync();
                publisher = await OpenChannelAsync(true, ct);
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            var props = new BasicProperties { Persistent = true, ContentType = "application/json", MessageId = messageId, Type = type };
            if (error is not null)
                props.Headers = new Dictionary<string, object?> { ["x-genpower-error"] = Encoding.UTF8.GetBytes(error[..Math.Min(error.Length, 900)]) };
            // Awaiting this call also awaits the broker confirm. Mandatory returns raise PublishException.
            await publisher.BasicPublishAsync(exchange, routingKey, mandatory: true, props, Encoding.UTF8.GetBytes(body), timeout.Token);
        }
        catch
        {
            if (publisher is not null)
            {
                await publisher.DisposeAsync();
                publisher = null;
            }
            throw;
        }
        finally { publishLock.Release(); }
    }
    public async ValueTask DisposeAsync()
    {
        if (publisher is not null)
            await publisher.DisposeAsync();
        if (connection is not null)
            await connection.DisposeAsync();
        connectionLock.Dispose();
        publishLock.Dispose();
    }
}

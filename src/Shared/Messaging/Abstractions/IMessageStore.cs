using GenPower.Contracts;
namespace GenPower.Messaging.Abstractions;

public sealed record PendingMessage(string Id, string MessageType, string RoutingKey, string Payload);
/// <summary>Each application implements this against its own database and local transaction.</summary>
public interface IMessageStore
{
    Task<IReadOnlyList<PendingMessage>> GetPendingAsync(CancellationToken ct);
    Task PublishedAsync(string id, CancellationToken ct);
    Task PublishFailedAsync(string id, string error, CancellationToken ct);
    Task ProcessAsync(MessageEnvelope envelope, CancellationToken ct);
    Task LogAsync(string? id, string type, string direction, string status, string? detail, CancellationToken ct);
}
public interface IMessageHandler
{
    Task HandleAsync(MessageEnvelope message, CancellationToken ct);
}
public interface IOutbox
{
    void Add<T>(T payload, string? correlationId = null);
}
public sealed class PermanentMessageException(string message) : Exception(message);

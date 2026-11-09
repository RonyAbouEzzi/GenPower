using GenPower.Client.Data;
using GenPower.Client.Models.Entities;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
namespace GenPower.Client.Messaging;

public sealed class OutboxWriter(ClientDbContext db) : IOutbox
{
    public void Add<T>(T payload, string? correlationId = null)
    {
        var envelope = MessageEnvelope.Create(payload, correlationId);
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = envelope.MessageId,
            MessageType = envelope.MessageType,
            RoutingKey = MessageRoutes.For(envelope.MessageType),
            Payload = envelope.Serialize(),
            CreatedAt = DateTime.UtcNow
        });
        db.MessageLogs.Add(new MessageLog
        {
            MessageId = envelope.MessageId,
            MessageType = envelope.MessageType,
            Direction = "Outgoing",
            Status = "Queued",
            CreatedAt = DateTime.UtcNow
        });
    }
}

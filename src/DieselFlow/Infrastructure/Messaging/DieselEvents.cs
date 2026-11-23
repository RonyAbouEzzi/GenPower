using DieselManagement.Application.Abstractions;
using DieselManagement.Domain.Entities;
using GenPower.Contracts;
namespace DieselManagement.Infrastructure.Messaging;
public sealed class DieselEvents(IDieselRepository repo):IDieselEvents
{
    public void Publish<T>(T message,string? correlationId=null)
    {
        var envelope=MessageEnvelope.Create(message,correlationId);
        repo.Add(new OutboxMessage{Id=envelope.MessageId,MessageType=envelope.MessageType,RoutingKey=MessageRoutes.For(envelope.MessageType),Payload=envelope.Serialize()});
    }
    public void Notify(string title,string body,string? orderId=null,string? customerId=null,string? role=null,string? warehouseId=null,string? userId=null)
        =>repo.Add(new Notification{Title=title,Body=body,OrderId=orderId,CustomerId=customerId,Role=role,WarehouseId=warehouseId,UserId=userId});
    public void Audit(string actor,string action,string entity,string detail)
        =>repo.Add(new AuditLog{ActorId=actor,Action=action,EntityId=entity,Detail=detail[..Math.Min(detail.Length,1000)]});
}

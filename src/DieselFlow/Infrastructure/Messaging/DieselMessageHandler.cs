using DieselManagement.Application.Services;
using DieselManagement.Application.Abstractions;
using DieselManagement.Domain;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
namespace DieselManagement.Infrastructure.Messaging;
public sealed class DieselMessageHandler(OrderService orders,BillingService billing,IDieselEvents events):IMessageHandler
{
    public async Task HandleAsync(MessageEnvelope e,CancellationToken ct)
    {
        switch(e.MessageType){
            case nameof(DieselOrderPlaced):
                var placed=e.Read<DieselOrderPlaced>();
                try{await orders.ReceiveAsync(placed,ct);}catch(RuleException ex) when(!ex.Message.Contains("published a diesel price")){
                    events.Publish(new DieselOrderRejected(placed.OrderId,placed.GeneratorOwnerId,ex.Message,DateTime.UtcNow));}break;
            case nameof(DieselOrderCancellationRequested):await orders.ExternalCancellationAsync(e.Read<DieselOrderCancellationRequested>(),ct);break;
            case nameof(DieselPaymentRecorded):await billing.ExternalPaymentAsync(e.Read<DieselPaymentRecorded>(),orders,ct);break;
            case nameof(DieselDeliveryAcknowledged):var m=e.Read<DieselDeliveryAcknowledged>();var o=await orders.ExternalOrder(m.OrderId,m.GeneratorOwnerId,ct);await orders.AcknowledgeAsync(new Actor("GenPower",Roles.Customer,CustomerId:o.CustomerId),o.Id,m.ReceivedQuantity,null,ct);break;
            default:throw new PermanentMessageException("Unsupported diesel supplier message.");
        }
    }
}

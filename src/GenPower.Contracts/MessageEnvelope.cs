using System.Text.Json;
namespace GenPower.Contracts;

/// <summary>Versioned wire format; contains data, never EF entities or executable type names.</summary>
public sealed record MessageEnvelope(string MessageId, string MessageType, int SchemaVersion,
    DateTime OccurredAtUtc, string CorrelationId, JsonElement Payload)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static MessageEnvelope Create<T>(T message, string? correlationId = null) => new(
        message is IDieselEvent diesel ? diesel.MessageId : Guid.NewGuid().ToString(), typeof(T).Name, 1, DateTime.UtcNow,
        correlationId ?? Guid.NewGuid().ToString(), JsonSerializer.SerializeToElement(message, Json));
    public T Read<T>() => Payload.Deserialize<T>(Json) ?? throw new JsonException("Message payload is empty.");
    public string Serialize() => JsonSerializer.Serialize(this, Json);
    public void Validate()
    {
        if (!Guid.TryParse(MessageId, out _) || !Guid.TryParse(CorrelationId, out _) || SchemaVersion != 1)
            throw new JsonException("Invalid envelope identifier or unsupported schema version.");
        _ = MessageRoutes.For(MessageType);
    }
}

public static class MessageRoutes
{
    public const string Exchange = "genpower.events";
    public const string DeadLetterExchange = "genpower.dlx";
    public static string For(string type) => type switch
    {
        nameof(CustomerProfileUpdated) => "client.customer.updated",
        nameof(PlanChangeRequested) => "client.plan.requested",
        nameof(PaymentResultRecorded) => "client.payment.result",
        nameof(PlanCatalogueUpdated) => "admin.plans.updated",
        nameof(SubscriptionUpdated) => "admin.subscription.updated",
        nameof(PlanChangeDecided) => "admin.plan.decided",
        nameof(MeterReadingPosted) => "admin.reading.posted",
        nameof(InvoiceUpdated) => "admin.invoice.updated",
        nameof(DieselOrderPlaced) => "genpower.order.placed",
        nameof(DieselOrderCancellationRequested) => "genpower.order.cancellation",
        nameof(DieselPaymentRecorded) => "genpower.payment.recorded",
        nameof(DieselDeliveryAcknowledged) => "genpower.delivery.acknowledged",
        nameof(DieselOrderApproved) => "diesel.order.approved",
        nameof(DieselOrderRejected) => "diesel.order.rejected",
        nameof(DieselDeliveryScheduled) => "diesel.delivery.scheduled",
        nameof(DieselDelivered) => "diesel.delivery.delivered",
        nameof(DieselOrderCancelled) => "diesel.order.cancelled",
        nameof(DieselDeliveryProgressed) => "diesel.delivery.progress",
        nameof(DieselPriceCatalogueUpdated) => "diesel.prices.updated",
        nameof(DieselInvoiceUpdated) => "diesel.invoice.updated",
        nameof(DieselPaymentConfirmed) => "diesel.payment.confirmed",
        _ => throw new JsonException("Unknown message type.")
    };
}

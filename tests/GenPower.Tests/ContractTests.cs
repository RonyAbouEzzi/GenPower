using GenPower.Contracts;
using System.Text.Json;

namespace GenPower.Tests;

public sealed class ContractTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("existing-subscription")]
    public void Plan_requests_support_initial_choice_and_existing_subscription_changes(string? subscription)
    {
        var request = new PlanChangeRequested(Guid.NewGuid().ToString(), "resident", subscription, "selected-plan", "Selected by the resident", DateTime.UtcNow);
        var sent = MessageEnvelope.Create(request);
        var received = JsonSerializer.Deserialize<MessageEnvelope>(sent.Serialize(), MessageEnvelope.Json)!;
        received.Validate();
        Assert.Equal(request, received.Read<PlanChangeRequested>());
        Assert.Equal("client.plan.requested", MessageRoutes.For(received.MessageType));
    }

    [Fact]
    public void Wire_roundtrip_preserves_decimal_money_and_correlation()
    {
        var payload = new PaymentResultRecorded(Guid.NewGuid().ToString(), "dummy-123", Guid.NewGuid().ToString(), "customer", 35.17m, "USD", "Succeeded", DateTime.UtcNow);
        var sent = MessageEnvelope.Create(payload);
        var received = JsonSerializer.Deserialize<MessageEnvelope>(sent.Serialize(), MessageEnvelope.Json)!;
        received.Validate();
        Assert.Equal(sent.CorrelationId, received.CorrelationId);
        Assert.Equal(payload, received.Read<PaymentResultRecorded>());
        Assert.Equal("client.payment.result", MessageRoutes.For(received.MessageType));
    }

    [Fact]
    public void Unknown_type_and_future_schema_are_rejected()
    {
        var envelope = MessageEnvelope.Create(new CustomerProfileUpdated("1", "Resident", "r@example.test", "+96170123456", "Beirut", 1));
        Assert.Throws<JsonException>(() => (envelope with { SchemaVersion = 999 }).Validate());
        Assert.Throws<JsonException>(() => (envelope with { MessageType = "System.IO.File" }).Validate());
        Assert.Throws<JsonException>(() => (envelope with { MessageId = "invalid" }).Validate());
    }
}

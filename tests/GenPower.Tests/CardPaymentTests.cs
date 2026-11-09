using System.Security.Cryptography;
using System.Text;
using GenPower.Client.Integrations;
using GenPower.Client.Services;
using GenPower.Admin.Services;
using Microsoft.Extensions.Configuration;
namespace GenPower.Tests;

public sealed class CardPaymentTests
{
    [Theory]
    [InlineData(35, 5, 40)]
    [InlineData(90, 7.50, 97.50)]
    [InlineData(0, 0, 0)]
    public void Maintenance_is_added_once(decimal energy, decimal maintenance, decimal total) => Assert.Equal(total, BillingRules.WithMaintenance(energy, maintenance));
    [Theory]
    [InlineData(-1)]
    [InlineData(.001)]
    [InlineData(1000001)]
    public void Invalid_maintenance_is_rejected(decimal value) => Assert.Throws<GenPower.Admin.Services.BusinessRuleException>(() => BillingRules.WithMaintenance(50, value));
    [Fact]
    public void Stripe_amount_validation_preserves_cents_and_rejects_unsupported_values()
    {
        Assert.Equal(9750, StripePaymentGateway.Cents(97.50m, "USD"));
        foreach (var amount in new[] { 0m, .49m, 1.001m, 1000000m })
            Assert.Throws<GenPower.Client.Services.BusinessRuleException>(() => StripePaymentGateway.Cents(amount, "USD"));
        Assert.False(StripePaymentGateway.TestKey("sk_live_not-allowed-in-this-project"));
        Assert.False(StripePaymentGateway.ValidBase("http://external.example"));
        Assert.False(StripePaymentGateway.ValidBase("https://example.test/?redirect=bad"));
        Assert.True(StripePaymentGateway.ValidBase("http://localhost:5101"));
    }
    [Fact]
    public void Webhook_requires_an_authentic_recent_signature_and_test_mode()
    {
        const string secret = "whsec_unit_fixture_not_an_account_key";
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { { "Stripe:WebhookSecret", secret } }).Build();
        var gateway = new StripePaymentGateway(config);
        var reference = Guid.NewGuid().ToString();
        var body = "{\"id\":\"evt_fixture\",\"object\":\"event\",\"type\":\"checkout.session.completed\",\"livemode\":false,\"data\":{\"object\":{\"id\":\"cs_test_fixture\",\"object\":\"checkout.session\",\"client_reference_id\":\"" + reference + "\"}}}";
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string Sign(string payload, long time) => "t=" + time + ",v1=" + Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(time + "." + payload))).ToLowerInvariant();
        Assert.Equal(reference, gateway.VerifyWebhook(body, Sign(body, now))!.Reference);
        Assert.ThrowsAny<Exception>(() => gateway.VerifyWebhook(body + " ", Sign(body, now)));
        Assert.ThrowsAny<Exception>(() => gateway.VerifyWebhook(body, Sign(body, now - 600)));
        Assert.ThrowsAny<Exception>(() => gateway.VerifyWebhook(body, ""));
        var live = body.Replace("\"livemode\":false", "\"livemode\":true");
        Assert.Throws<GenPower.Client.Services.BusinessRuleException>(() => gateway.VerifyWebhook(live, Sign(live, now)));
    }
}

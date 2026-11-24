using GenPower.Client.Data;
using GenPower.Client.Integrations;
using GenPower.Client.Models.Entities;
using GenPower.Client.Services;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Tests;

[Collection("Monthly billing database")]
public sealed class CardCheckoutIntegrationTests
{
    [RequiresReadingDatabases]
    public async Task Payment_requires_the_right_resident_amount_and_verified_provider_result_and_is_idempotent()
    {
        await using var db = new ClientDbContext(new DbContextOptionsBuilder<ClientDbContext>().UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")!).Options);
        var id = Guid.NewGuid().ToString();
        var gateway = new FakeGateway();
        var outbox = new GenPower.Client.Messaging.OutboxWriter(db);
        var service = new CardCheckoutService(db, gateway, outbox);
        db.InvoiceCopies.Add(new InvoiceCopy { Id = id, CustomerId = id, SubscriptionId = id, Period = "2026-11", BillingType = "Fixed", PlanName = "Test payment", Amps = 5, FixedAmount = 90, Maintenance = 7.5m, Total = 97.5m, Currency = "USD", Status = "Issued", IssuedAt = DateTime.UtcNow, DueDate = DateTime.UtcNow.AddDays(15), Version = 1 });
        await db.SaveChangesAsync();
        try
        {
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.StartAsync("different-resident", id, default));
            var first = await service.StartAsync(id, id, default);
            var second = await service.StartAsync(id, id, default);
            Assert.Equal(first.Id, second.Id);
            Assert.Equal(1, await db.CardCheckouts.CountAsync(c => c.InvoiceId == id));
            Assert.Empty(await db.PaymentAttempts.Where(p => p.InvoiceId == id).ToListAsync());
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.RefreshAsync(first.Id, gateway.Session!.Id, "different-resident", default));
            var normal = gateway.Session!;
            gateway.Session = normal with
            {
                Status = "complete",
                PaymentStatus = "paid",
                PaymentIntent = "pi_fixture_" + id,
                Amount = 9751
            };
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.RefreshAsync(first.Id, normal.Id, id, default));
            Assert.Empty(await db.PaymentAttempts.Where(p => p.InvoiceId == id).ToListAsync());
            gateway.Session = gateway.Session with
            {
                Amount = 9750
            };
            await service.RefreshAsync(first.Id, normal.Id, id, default);
            await service.RefreshAsync(first.Id, normal.Id, id, default);
            Assert.Equal(1, await db.PaymentAttempts.CountAsync(p => p.SuccessfulInvoiceId == id));
            Assert.Equal(1, await db.OutboxMessages.CountAsync(m => m.MessageType == "PaymentResultRecorded" && m.Payload.Contains(id)));
            Assert.Equal(97.5m, (await db.PaymentAttempts.SingleAsync(p => p.InvoiceId == id)).Amount);
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.StartAsync(id, id, default));
        }
        finally
        {
            await db.OutboxMessages.Where(p => p.Payload.Contains(id)).ExecuteDeleteAsync();
            await db.PaymentAttempts.Where(p => p.InvoiceId == id).ExecuteDeleteAsync();
            await db.CardCheckouts.Where(p => p.InvoiceId == id).ExecuteDeleteAsync();
            await db.InvoiceCopies.Where(p => p.Id == id).ExecuteDeleteAsync();
        }
    }
    [RequiresReadingDatabases]
    public async Task Abandoned_checkout_is_released_only_after_a_successful_provider_lookup()
    {
        await using var db = new ClientDbContext(new DbContextOptionsBuilder<ClientDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")!).Options);
        var id = Guid.NewGuid().ToString();
        var gateway = new FakeGateway();
        var service = new CardCheckoutService(db, gateway, new GenPower.Client.Messaging.OutboxWriter(db));
        db.InvoiceCopies.Add(new InvoiceCopy { Id = id, CustomerId = id, SubscriptionId = id, Period = "2026-11", BillingType = "Fixed", PlanName = "Test payment", Amps = 5, Total = 100, PaidAmount = 25, Currency = "USD", Status = "Issued", IssuedAt = DateTime.UtcNow, DueDate = DateTime.UtcNow.AddDays(15), Version = 1 });
        var original = new CardCheckout { Id = Guid.NewGuid().ToString(), InvoiceId = id, CustomerId = id, Amount = 75, Currency = "USD", ActiveInvoiceId = id, CreatedAt = DateTime.UtcNow.AddHours(-25) };
        db.CardCheckouts.Add(original);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        try
        {
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.StartAsync(id, id, default));
            gateway.LookupUnavailable = true;
            await Assert.ThrowsAsync<HttpRequestException>(() => service.ReconcileAsync(original.Id, default));
            Assert.True(await db.CardCheckouts.AnyAsync(c => c.Id == original.Id && c.ActiveInvoiceId == id));
            gateway.LookupUnavailable = false;
            await service.ReconcileAsync(original.Id, default);
            var expired = await db.CardCheckouts.AsNoTracking().SingleAsync(c => c.Id == original.Id);
            Assert.Equal("Expired", expired.Status);
            Assert.Null(expired.ActiveInvoiceId);
            var replacement = await service.StartAsync(id, id, default);
            Assert.NotEqual(original.Id, replacement.Id);
            Assert.Equal(75m, replacement.Amount);

            await db.CardCheckouts.Where(c => c.Id == replacement.Id).ExecuteUpdateAsync(s => s
                .SetProperty(c => c.CreatedAt, original.CreatedAt).SetProperty(c => c.Status, "Creating")
                .SetProperty(c => c.ProviderSessionId, (string?)null));
            db.ChangeTracker.Clear();
            gateway.Session = gateway.Session! with { Status = "complete", PaymentStatus = "paid", PaymentIntent = "pi_recovered_" + id };
            await service.ReconcileAsync(replacement.Id, default);
            await service.ReconcileAsync(replacement.Id, default);
            Assert.Equal(75m, (await db.PaymentAttempts.SingleAsync(p => p.SuccessfulInvoiceId == id)).Amount);
            Assert.Equal(1, await db.OutboxMessages.CountAsync(m => m.MessageType == "PaymentResultRecorded" && m.Payload.Contains(id)));
        }
        finally
        {
            await db.OutboxMessages.Where(p => p.Payload.Contains(id)).ExecuteDeleteAsync();
            await db.PaymentAttempts.Where(p => p.InvoiceId == id).ExecuteDeleteAsync();
            await db.CardCheckouts.Where(p => p.InvoiceId == id).ExecuteDeleteAsync();
            await db.InvoiceCopies.Where(p => p.Id == id).ExecuteDeleteAsync();
        }
    }

    private sealed class FakeGateway : IPaymentGateway
    {
        public bool Configured => true; public CardSession? Session;
        public Task<CardSession> CreateAsync(CheckoutRequest r, CancellationToken ct)
        {
            Session ??= new("cs_test_" + r.Id, r.Id, r.InvoiceId, r.CustomerId, (long)(r.Amount * 100), "usd", "open", "unpaid", null, "https://checkout.stripe.com/c/pay/cs_test_fixture", false);
            return Task.FromResult(Session);
        }
        public Task<CardSession> ReadAsync(string id, CancellationToken ct) => Task.FromResult(Session!);
        public bool LookupUnavailable { get; set; }
        public Task<CardSession?> FindAsync(string checkoutId, DateTime createdFrom, DateTime createdThrough, CancellationToken ct) =>
            LookupUnavailable ? Task.FromException<CardSession?>(new HttpRequestException("Fixture provider unavailable."))
                : Task.FromResult(Session?.Reference == checkoutId ? Session : null);
        public CardEvent? VerifyWebhook(string body, string signature) => throw new NotSupportedException();
    }
}

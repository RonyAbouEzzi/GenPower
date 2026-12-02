using System.Security.Claims;
using System.Text.Json;
using GenPower.Admin.Fuel;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using GenPower.Client.Integrations;
using GenPower.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Tests;

[Collection("Monthly billing database")]
public sealed class FuelCheckoutIntegrationTests
{
    [RequiresReadingDatabases]
    public async Task Owned_invoice_waits_for_reservation_and_queues_a_verified_payment_once()
    {
        await using var db = new FuelDbContext(new DbContextOptionsBuilder<FuelDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")!).Options);
        var order = new FuelOrder { OwnerId = Guid.NewGuid().ToString() };
        var invoice = new FuelInvoice { OrderId = order.Id, OwnerId = order.OwnerId, Number = order.Id, Total = 100 };
        db.Orders.Add(order);
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var http = new DefaultHttpContext();
        var scope = new ManagerScope(new HttpContextAccessor { HttpContext = http });
        var gateway = new TestGateway();
        var service = new FuelCheckoutService(db, new FuelService(db, null!, scope, null!), gateway);
        try
        {
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.StartAsync(order.Id, invoice.Id, default));
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ManagerScope.Claim, order.OwnerId)], "Test"));

            await using var concurrentDb = new FuelDbContext(new DbContextOptionsBuilder<FuelDbContext>()
                .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")!).Options);
            var concurrent = new FuelCheckoutService(concurrentDb, new FuelService(concurrentDb, null!, scope, null!), gateway);
            var redirects = await Task.WhenAll(service.StartAsync(order.Id, invoice.Id, default),
                concurrent.StartAsync(order.Id, invoice.Id, default));
            Assert.All(redirects, redirect => Assert.Null(redirect));
            Assert.Equal(0, gateway.Created);
            var payment = await db.Payments.AsNoTracking().SingleAsync(p => p.InvoiceId == invoice.Id);
            Assert.Equal("Reserving", payment.Outcome);
            db.ChangeTracker.Clear();
            var handler = new FuelMessageHandler(db, null!);
            await handler.HandleAsync(MessageEnvelope.Create(new DieselPaymentConfirmed(order.Id, order.OwnerId,
                payment.Id, invoice.Id, payment.Amount, "Pending", "Balance reserved", DateTime.UtcNow)), default);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            Assert.Equal("https://checkout.stripe.com/test", await service.StartAsync(order.Id, invoice.Id, default));
            Assert.Equal("https://checkout.stripe.com/test", await service.StartAsync(order.Id, invoice.Id, default));
            Assert.Equal(1, gateway.Created);
            var session = gateway.Session!;
            gateway.Session = session with { Status = "complete", PaymentStatus = "paid", PaymentIntent = "pi_fixture", Amount = 10001 };
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.RefreshAsync(payment.Id, session.Id, default));

            gateway.Session = gateway.Session with { Amount = 10000 };
            Assert.Equal("Queued", await service.RefreshAsync(payment.Id, session.Id, default));
            Assert.Equal("Queued", await service.RefreshAsync(payment.Id, session.Id, default));
            var results = await db.Outbox.Where(m => m.Payload.Contains(payment.Id)).ToListAsync();
            Assert.Equal(2, results.Count);
            var outcomes = results.Select(m => JsonSerializer.Deserialize<MessageEnvelope>(m.Payload, MessageEnvelope.Json)!
                .Read<DieselPaymentRecorded>().Outcome).ToArray();
            Assert.Contains("Pending", outcomes);
            Assert.Contains("Success", outcomes);
            Assert.Null(await service.StartAsync(order.Id, invoice.Id, default));
        }
        finally
        {
            await db.Outbox.Where(p => p.Payload.Contains(order.Id)).ExecuteDeleteAsync();
            await db.History.Where(p => p.OrderId == order.Id).ExecuteDeleteAsync();
            await db.Payments.Where(p => p.InvoiceId == invoice.Id).ExecuteDeleteAsync();
            await db.Invoices.Where(p => p.Id == invoice.Id).ExecuteDeleteAsync();
            await db.Orders.Where(p => p.Id == order.Id).ExecuteDeleteAsync();
        }
    }

    private sealed class TestGateway : IPaymentGateway
    {
        public int Created { get; private set; }
        public bool Configured => true;
        public CardSession? Session { get; set; }

        public Task<CardSession> CreateAsync(CheckoutRequest request, CancellationToken ct)
        {
            Assert.True(request.IsFuelInvoice);
            Created++;
            Session = new("cs_test_fixture", request.Id, request.InvoiceId, request.CustomerId, 10000, "usd",
                "open", "unpaid", null, "https://checkout.stripe.com/test", false);
            return Task.FromResult(Session);
        }

        public Task<CardSession> ReadAsync(string sessionId, CancellationToken ct) => Task.FromResult(Session!);
        public Task<CardSession?> FindAsync(string checkoutId, DateTime createdFrom, DateTime createdThrough, CancellationToken ct) =>
            Task.FromResult(Session);
        public CardEvent? VerifyWebhook(string body, string signature) => throw new NotSupportedException();
    }
}

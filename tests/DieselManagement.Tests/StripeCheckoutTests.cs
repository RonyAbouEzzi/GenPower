using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DieselManagement.Application.Abstractions;
using DieselManagement.Application.Services;
using DieselManagement.Domain;
using DieselManagement.Domain.Entities;
using DieselManagement.Infrastructure.Payments;
using Microsoft.Extensions.Configuration;

namespace DieselManagement.Tests;

public sealed class StripeCheckoutTests
{
    private const string SigningSecret = "whsec_example_for_local_unit_tests";
    private static readonly Actor Customer = new("user-1", Roles.Customer, CustomerId: "customer-1");

    [Fact]
    public void Test_key_and_signed_test_webhook_are_required()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Stripe:SecretKey"] = "sk_live_example_for_local_unit_tests",
            ["Stripe:PublicBaseUrl"] = "http://localhost:5102",
            ["Stripe:WebhookSecret"] = SigningSecret
        }).Build();
        var gateway = new StripeCheckoutGateway(config);
        Assert.False(gateway.Configured);
        config["Stripe:SecretKey"] = "sk_test_example_for_local_unit_tests";
        Assert.True(gateway.WebhooksConfigured);

        var attempt = Guid.NewGuid().ToString();
        var body = EventBody(attempt);
        var signature = Sign(body);
        Assert.Equal(new StripeCheckoutEvent(attempt, "cs_test_example"), gateway.VerifyWebhook(body, signature));
        Assert.Throws<Stripe.StripeException>(() => gateway.VerifyWebhook(body + " ", signature));
        Assert.Throws<Stripe.StripeException>(() => gateway.VerifyWebhook(body, Sign(body, DateTimeOffset.UtcNow.AddMinutes(-10))));
        Assert.Null(gateway.VerifyWebhook(EventBody(attempt, app: "genpower"), Sign(EventBody(attempt, app: "genpower"))));
        var liveEvent = EventBody(attempt, live: true);
        Assert.Throws<RuleException>(() => gateway.VerifyWebhook(liveEvent, Sign(liveEvent)));
    }

    [Fact]
    public async Task Checkout_reserves_balance_and_verifies_the_payment_once()
    {
        var scenario = new Scenario();
        var started = await scenario.Checkout.StartAsync(Customer, scenario.Invoice.Id, default);
        var retried = await scenario.Checkout.StartAsync(Customer, scenario.Invoice.Id, default);
        Assert.Equal(started.AttemptId, retried.AttemptId);
        var attempt = Assert.Single(scenario.Repo.Query<Payment>());
        Assert.Equal(140m, attempt.Amount);
        Assert.Equal("Unpaid", scenario.Invoice.Status);
        await Assert.ThrowsAsync<RuleException>(() => scenario.Billing.ConfirmAsync(Customer, attempt.Id, "Success"));
        await Assert.ThrowsAsync<RuleException>(() => scenario.Billing.PayAsync(Customer, scenario.Invoice.Id, 1m,
            "Simulation", "Success", Guid.NewGuid().ToString(), ""));

        Assert.Equal("Pending", await scenario.RefreshAsync(attempt, Customer));
        scenario.Gateway.Session = scenario.Gateway.Session! with { Status = "complete", PaymentStatus = "paid", PaymentIntent = "pi_example" };
        Assert.Equal("Success", await scenario.RefreshAsync(attempt, Customer));
        Assert.Equal("Success", await scenario.RefreshAsync(attempt, null));
        Assert.Equal(0m, scenario.Invoice.BalanceDue);
        Assert.Equal("Paid", scenario.Invoice.Status);
        Assert.Equal(1, scenario.Events.AuditCount);
        await Assert.ThrowsAsync<RuleException>(() => scenario.Billing.RefundAsync(new("admin", Roles.Admin),
            scenario.Invoice.Id, 1m, "Test", Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task An_expired_checkout_releases_the_balance_without_recording_payment()
    {
        var scenario = new Scenario();
        var started = await scenario.Checkout.StartAsync(Customer, scenario.Invoice.Id, default);
        var attempt = Assert.Single(scenario.Repo.Query<Payment>());
        scenario.Gateway.Session = started.Session with { Status = "expired" };
        Assert.Equal("expired", (await scenario.Checkout.StartAsync(Customer, scenario.Invoice.Id, default)).Session.Status);
        Assert.Equal("Failed", await scenario.RefreshAsync(attempt, null));
        Assert.Equal(140m, scenario.Invoice.BalanceDue);
        scenario.Gateway.Session = null;
        var retried = await scenario.Checkout.StartAsync(Customer, scenario.Invoice.Id, default);
        Assert.NotEqual(started.AttemptId, retried.AttemptId);
    }

    [Fact]
    public async Task A_forged_checkout_or_another_customers_invoice_cannot_be_paid()
    {
        var scenario = new Scenario();
        var other = Customer with { CustomerId = "customer-2" };
        await Assert.ThrowsAsync<RuleException>(() => scenario.Checkout.StartAsync(other, scenario.Invoice.Id, default));
        var started = await scenario.Checkout.StartAsync(Customer, scenario.Invoice.Id, default);
        var attempt = Assert.Single(scenario.Repo.Query<Payment>());
        var paid = started.Session with { Status = "complete", PaymentStatus = "paid", PaymentIntent = "pi_example" };
        scenario.Gateway.Session = paid;
        await Assert.ThrowsAsync<RuleException>(() => scenario.RefreshAsync(attempt, other));
        foreach (var invalid in new[] { paid with { Amount = 9000 }, paid with { Currency = "eur" },
                     paid with { InvoiceId = "another-invoice" }, paid with { App = "genpower" }, paid with { LiveMode = true } })
        {
            scenario.Gateway.Session = invalid;
            await Assert.ThrowsAsync<RuleException>(() => scenario.RefreshAsync(attempt, null));
        }
        Assert.Equal("Pending", attempt.Outcome);
        Assert.Equal(0m, scenario.Invoice.PaidAmount);
    }

    private static string EventBody(string attempt, bool live = false, string app = StripeCheckoutSession.Application) =>
        JsonSerializer.Serialize(new
        {
            id = "evt_example", @object = "event", type = "checkout.session.completed", livemode = live,
            data = new { @object = new { id = "cs_test_example", @object = "checkout.session", client_reference_id = attempt, metadata = new { app } } }
        });

    private static string Sign(string body, DateTimeOffset? time = null)
    {
        var timestamp = (time ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(SigningSecret), Encoding.UTF8.GetBytes($"{timestamp}.{body}"));
        return $"t={timestamp},v1={Convert.ToHexStringLower(mac)}";
    }

    private sealed class Scenario
    {
        public MemoryRepository Repo { get; } = new();
        public CheckoutGateway Gateway { get; } = new();
        public RecordingEvents Events { get; } = new();
        public Invoice Invoice { get; }
        public BillingService Billing { get; }
        public StripeCheckoutService Checkout { get; }
        public Scenario()
        {
            var order = new DieselOrder { CustomerId = Customer.CustomerId! };
            Invoice = new Invoice { OrderId = order.Id, CustomerId = Customer.CustomerId!, Total = 140m };
            Repo.Add(order);
            Repo.Add(Invoice);
            Billing = new BillingService(Repo, Events);
            Checkout = new StripeCheckoutService(Repo, Billing, Gateway);
        }
        public Task<string?> RefreshAsync(Payment payment, Actor? actor) =>
            Checkout.RefreshAsync(payment.AttemptId, "cs_test_example", Invoice.Id, actor, default);
    }

    private sealed class CheckoutGateway : IStripeCheckoutGateway
    {
        public bool Configured => true;
        public bool WebhooksConfigured => true;
        public StripeCheckoutSession? Session { get; set; }
        public Task<StripeCheckoutSession> CreateAsync(StripeCheckoutRequest checkout, CancellationToken ct)
        {
            var initial = new StripeCheckoutSession("cs_test_example", checkout.AttemptId, checkout.InvoiceId,
                StripeCheckoutSession.Application, StripeCheckoutRequest.UsdCents(checkout.Amount), "usd", "payment",
                "open", "unpaid", null, "https://checkout.stripe.com/test", false);
            Session ??= initial;
            return Task.FromResult(initial);
        }
        public Task<StripeCheckoutSession> ReadAsync(string sessionId, CancellationToken ct) =>
            Task.FromResult(Session ?? throw new InvalidOperationException("Create the test session first."));
        public Task<StripeCheckoutSession?> FindAsync(string attemptId, DateTime from, DateTime through, CancellationToken ct) =>
            Task.FromResult(Session);
        public StripeCheckoutEvent? VerifyWebhook(string body, string signature) => throw new NotSupportedException();
    }

    private sealed class RecordingEvents : IDieselEvents
    {
        public int AuditCount { get; private set; }
        public void Publish<T>(T message, string? correlationId = null) { }
        public void Notify(string title, string body, string? orderId = null, string? customerId = null,
            string? role = null, string? warehouseId = null, string? userId = null) { }
        public void Audit(string actor, string action, string entity, string detail) => AuditCount++;
    }

    private sealed class MemoryRepository : IDieselRepository
    {
        private readonly List<Entity> rows = [];
        public IQueryable<T> Query<T>(bool tracking = false) where T : Entity => rows.OfType<T>().AsQueryable();
        public Task<T?> FindAsync<T>(string id, CancellationToken ct = default) where T : Entity =>
            Task.FromResult(Query<T>().SingleOrDefault(row => row.Id == id));
        public async Task<T> LockAsync<T>(string id, CancellationToken ct = default) where T : Entity =>
            await FindAsync<T>(id, ct) ?? throw new RuleException("Record not found.");
        public Task<List<T>> ListAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.ToList());
        public Task<T?> FirstAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.FirstOrDefault());
        public Task<bool> AnyAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.Any());
        public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.Count());
        public void Add<T>(T entity) where T : Entity => rows.Add(entity);
        public Task SaveAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<IDieselTransaction> BeginAsync(CancellationToken ct = default) => Task.FromResult<IDieselTransaction>(new Transaction());
        public Task<string> NumberAsync(string series, string prefix, CancellationToken ct = default) => throw new NotSupportedException();

        private sealed class Transaction : IDieselTransaction
        {
            public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}

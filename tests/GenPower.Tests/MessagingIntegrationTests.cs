using GenPower.Client.Data;
using GenPower.Client.Hubs;
using GenPower.Client.Messaging;
using GenPower.Contracts;
using GenPower.Messaging.Configuration;
using GenPower.Messaging.Transport;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GenPower.Tests;

public sealed class RequiresMySqlAttribute : FactAttribute
{
    public RequiresMySqlAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")))
            Skip = "Set GENPOWER_TEST_CLIENT_DB to an isolated Client test database initialized with client.sql.";
    }
}
public sealed class RequiresRabbitAttribute : FactAttribute
{
    public RequiresRabbitAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GENPOWER_TEST_RABBIT_PASSWORD")))
            Skip = "Set GENPOWER_TEST_RABBIT_PASSWORD to run against a local test broker.";
    }
}

public sealed class MessagingIntegrationTests
{
    [RequiresMySql]
    public async Task Invoice_consumer_inserts_once_and_ignores_stale_updates()
    {
        var options = new DbContextOptionsBuilder<ClientDbContext>().UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")!).Options;
        await using var db = new ClientDbContext(options);
        var invoice = new InvoiceUpdated(Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), "2026-11", "Fixed", "Integration fixed", 5, null, null, null, null, null, null, 50, 50, 0, "USD", "Issued", DateTime.UtcNow, DateTime.UtcNow.AddDays(15), 1);
        var issued = MessageEnvelope.Create(invoice);
        var paid = MessageEnvelope.Create(invoice with
        {
            PaidAmount = 50,
            Status = "Paid",
            Version = 2
        });
        var stale = MessageEnvelope.Create(invoice);
        var store = new EfMessageStore(db, new ClientMessageHandler(db), new SilentHub(), NullLogger<EfMessageStore>.Instance);
        try
        {
            await store.ProcessAsync(issued, default);
            await store.ProcessAsync(issued, default);
            await store.ProcessAsync(paid, default);
            await store.ProcessAsync(stale, default);
            db.ChangeTracker.Clear();
            var actual = await db.InvoiceCopies.SingleAsync(x => x.Id == invoice.InvoiceId);
            Assert.Equal("Paid", actual.Status);
            Assert.Equal(50m, actual.PaidAmount);
            Assert.Equal(1, await db.ProcessedMessages.CountAsync(x => x.Id == issued.MessageId));
            Assert.True(await db.MessageLogs.AnyAsync(x => x.MessageId == issued.MessageId && x.Status == "Duplicate"));
        }
        finally
        {
            string[] ids = [issued.MessageId, paid.MessageId, stale.MessageId];
            await db.InvoiceCopies.Where(x => x.Id == invoice.InvoiceId).ExecuteDeleteAsync();
            await db.ProcessedMessages.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync();
            await db.MessageLogs.Where(x => ids.Contains(x.MessageId!)).ExecuteDeleteAsync();
        }
    }

    [RequiresRabbit]
    public async Task Publisher_rejects_unroutable_messages_instead_of_claiming_delivery()
    {
        var options = Options.Create(new RabbitOptions { HostName = "127.0.0.1", Port = int.Parse(Environment.GetEnvironmentVariable("GENPOWER_TEST_RABBIT_PORT") ?? "5672"), UserName = "genpower", Password = Environment.GetEnvironmentVariable("GENPOWER_TEST_RABBIT_PASSWORD")!, VirtualHost = Environment.GetEnvironmentVariable("GENPOWER_TEST_RABBIT_VHOST") ?? "/", AppName = "GenPower" });
        await using var broker = new RabbitConnection(options, NullLogger<RabbitConnection>.Instance);
        await using var channel = await broker.OpenChannelAsync(false, default);
        Assert.True(broker.IsConnected);
        await Assert.ThrowsAsync<RabbitMQ.Client.Exceptions.PublishReturnException>(() => broker.PublishAsync(MessageRoutes.Exchange, "unrouted.test", "{}", Guid.NewGuid().ToString(), "Test", null, default));
    }

    private sealed class SilentHub : IHubContext<UpdatesHub>
    {
        public IHubClients Clients { get; } = new SilentClients();
        public IGroupManager Groups => throw new NotSupportedException();
    }
    private sealed class SilentClients : IHubClients
    {
        private readonly IClientProxy proxy = new SilentProxy();
        public IClientProxy All => proxy;
        public IClientProxy AllExcept(IReadOnlyList<string> x) => proxy;
        public IClientProxy Client(string x) => proxy;
        public IClientProxy Clients(IReadOnlyList<string> x) => proxy;
        public IClientProxy Group(string x) => proxy;
        public IClientProxy GroupExcept(string x, IReadOnlyList<string> y) => proxy;
        public IClientProxy Groups(IReadOnlyList<string> x) => proxy;
        public IClientProxy User(string x) => proxy;
        public IClientProxy Users(IReadOnlyList<string> x) => proxy;
    }
    private sealed class SilentProxy : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

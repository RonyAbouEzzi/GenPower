using GenPower.Admin.Data;
using GenPower.Admin.Fuel;
using GenPower.Admin.Messaging;
using GenPower.Admin.Models.Entities;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Tests;

[Collection("Monthly billing database")]
public sealed class WorkflowMessagingRegressionTests
{
    [RequiresReadingDatabases]
    public async Task Successful_card_payment_settles_the_remaining_invoice_balance_once()
    {
        var connection = Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB")!;
        await using var db = new AdminDbContext(new DbContextOptionsBuilder<AdminDbContext>().UseMySQL(connection).Options);
        await using var tx = await db.Database.BeginTransactionAsync();
        var id = Guid.NewGuid().ToString();
        var invoice = new Invoice
        {
            Id = id, CustomerId = id, SubscriptionId = id, GeneratorId = id, BillingType = "Fixed",
            Period = "2026-11", PlanName = "Test payment", Amps = 5, Total = 100, PaidAmount = 25,
            Currency = "USD", Status = "Issued", IssuedAt = DateTime.UtcNow, DueDate = DateTime.UtcNow.AddDays(15), Version = 1
        };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        var handler = new AdminMessageHandler(db, new OutboxWriter(db));
        var payment = new PaymentResultRecorded(id, "partial-" + id, id, id, 75, "USD", "Succeeded", DateTime.UtcNow);
        await Assert.ThrowsAsync<PermanentMessageException>(() => handler.HandleAsync(MessageEnvelope.Create(payment with { Amount = 100 }), default));
        await handler.HandleAsync(MessageEnvelope.Create(payment), default);
        await db.SaveChangesAsync();
        await handler.HandleAsync(MessageEnvelope.Create(payment), default);
        await db.SaveChangesAsync();

        Assert.Equal("Paid", invoice.Status);
        Assert.Equal(100m, invoice.PaidAmount);
        Assert.Equal(75m, (await db.PaymentLedgers.SingleAsync(p => p.InvoiceId == id)).Amount);
        Assert.Equal(1, await db.OutboxMessages.CountAsync(m => m.MessageType == nameof(InvoiceUpdated) && m.Payload.Contains(id)));
    }

    [RequiresReadingDatabases]
    public async Task Late_approval_restores_order_terms_without_reverting_delivery_status()
    {
        var connection = Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB")!;
        await using var db = new FuelDbContext(new DbContextOptionsBuilder<FuelDbContext>().UseMySQL(connection).Options);
        await using var tx = await db.Database.BeginTransactionAsync();
        var now = DateTime.UtcNow;
        var order = new FuelOrder { OwnerId = Guid.NewGuid().ToString(), RequestedLitres = 200, RequestedDate = now.AddDays(1), Price = 1, Total = 200 };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        var handler = new FuelMessageHandler(db, null!);
        var schedule = new DieselDeliveryScheduled(order.Id, order.OwnerId, Guid.NewGuid().ToString(), now.AddDays(1), "Scheduled", 150, now, Version: 3);
        await handler.HandleAsync(MessageEnvelope.Create(schedule), default);
        await db.SaveChangesAsync();
        var approval = new DieselOrderApproved(order.Id, order.OwnerId, 150, 1.2m, 20, 200, now, Version: 2);
        await handler.HandleAsync(MessageEnvelope.Create(approval), default);
        await db.SaveChangesAsync();

        Assert.Equal("Scheduled", order.Status);
        Assert.Equal(3, order.SupplierVersion);
        Assert.Equal(150m, order.ApprovedLitres);
        Assert.Equal(1.2m, order.Price);
        Assert.Equal(20m, order.Fee);
        Assert.Equal(200m, order.Total);
    }
}

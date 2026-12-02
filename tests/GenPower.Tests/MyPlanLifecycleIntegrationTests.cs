using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GenPower.Tests;

[Collection("Monthly billing database")]
public sealed class MyPlanLifecycleIntegrationTests
{
    [RequiresReadingDatabases]
    public async Task Cancellation_releases_capacity_once_and_reapplication_preserves_invoice_generator_history()
    {
        await using var db = new AdminDbContext(new DbContextOptionsBuilder<AdminDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB")!).Options);
        var first = Guid.NewGuid().ToString(); var second = Guid.NewGuid().ToString(); var actor = "lifecycle-" + first;
        string[] ids = [first, second];
        var repo = new AdminRepository(db); var outbox = new GenPower.Admin.Messaging.OutboxWriter(db);
        var service = new SubscriptionService(db, repo, outbox);
        var pricing = new MonthlyPricingService(db);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Billing:Currency"] = "USD" }).Build();
        var invoices = new InvoiceService(db, repo, outbox, config, pricing);
        try
        {
            db.Customers.Add(new() { Id = first, FullName = "Lifecycle resident", Email = first + "@example.test", Phone = "70000000", Address = "Beirut", Version = 1 });
            foreach (var id in ids)
            {
                db.Generators.Add(new() { Id = id, Name = "Lifecycle " + id, Location = "Beirut", CapacityAmps = 20, IsActive = true, Version = 1 });
                db.Plans.Add(new() { Id = id, GeneratorId = id, Name = "Lifecycle plan " + id, BillingType = "Fixed", Amps = id == first ? 5 : 10,
                    FixedMonthlyAmount = id == first ? 50 : 90, IsActive = true });
            }
            await db.SaveChangesAsync();
            var mismatch = await Assert.ThrowsAsync<BusinessRuleException>(() =>
                service.AssignAsync(new() { CustomerId = first, GeneratorId = second, PlanId = first }, actor, default));
            Assert.Contains("not assigned to this generator", mismatch.Message);
            await service.AssignAsync(new() { CustomerId = first, GeneratorId = first, PlanId = first }, actor, default);
            var subscription = await db.Subscriptions.SingleAsync(s => s.CustomerId == first);
            var subscriptionId = subscription.Id;
            var invoiceId = await invoices.IssueAsync(new() { SubscriptionId = subscriptionId, Period = BillingRules.CurrentPeriod }, actor, default);
            var cancelId = Guid.NewGuid().ToString();
            db.PlanChangeRequests.Add(new() { Id = cancelId, CustomerId = first, SubscriptionId = subscriptionId, RequestedPlanId = first,
                Action = "Cancel", Reason = "", Status = "Pending", SubmittedAt = DateTime.UtcNow, Version = 1 });
            await db.SaveChangesAsync();
            Assert.Equal("Approved", await service.DecideAsync(new() { Id = cancelId, Outcome = "Approved" }, actor, default));
            Assert.Equal("Cancelled", subscription.Status);
            Assert.Equal(0, (await db.Generators.FindAsync(first))!.AllocatedAmps);
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.DecideAsync(new() { Id = cancelId, Outcome = "Approved" }, actor, default));
            var applyId = Guid.NewGuid().ToString();
            db.PlanChangeRequests.Add(new() { Id = applyId, CustomerId = first, SubscriptionId = subscriptionId, RequestedPlanId = second,
                Action = "Subscribe", Reason = "", Status = "Pending", SubmittedAt = DateTime.UtcNow, Version = 1 });
            await db.SaveChangesAsync();
            await service.DecideAsync(new() { Id = applyId, Outcome = "Approved", GeneratorId = second }, actor, default);
            Assert.Equal(subscriptionId, subscription.Id);
            Assert.Equal("Active", subscription.Status);
            Assert.Equal(second, subscription.GeneratorId);
            Assert.Equal(10, (await db.Generators.FindAsync(second))!.AllocatedAmps);
            var invoice = await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoiceId);
            Assert.Equal(first, invoice.GeneratorId);
            Assert.Equal(50m, invoice.Total);
            var reports = await new ReportRepository(db).ReadAsync(BillingRules.CurrentPeriod, null, default);
            Assert.Equal(50m, reports.Single(r => r.Generator == "Lifecycle " + first).Billed);
            Assert.Equal(0m, reports.Single(r => r.Generator == "Lifecycle " + second).Billed);
            await Assert.ThrowsAsync<BusinessRuleException>(() => invoices.IssueAsync(new() { SubscriptionId = subscriptionId, Period = BillingRules.CurrentPeriod }, actor, default));
        }
        finally
        {
            await db.OutboxMessages.Where(m => m.Payload.Contains(first) || m.Payload.Contains(second)).ExecuteDeleteAsync();
            await db.AuditLogs.Where(a => a.Actor == actor).ExecuteDeleteAsync();
            await db.PlanChangeRequests.Where(r => r.CustomerId == first).ExecuteDeleteAsync();
            await db.Invoices.Where(i => i.CustomerId == first).ExecuteDeleteAsync();
            await db.Subscriptions.Where(s => s.CustomerId == first).ExecuteDeleteAsync();
            await db.Customers.Where(c => c.Id == first).ExecuteDeleteAsync();
            await db.PlanMonthlyPrices.Where(p => ids.Contains(p.PlanId)).ExecuteDeleteAsync();
            await db.Plans.Where(p => ids.Contains(p.Id)).ExecuteDeleteAsync();
            await db.Generators.Where(g => ids.Contains(g.Id)).ExecuteDeleteAsync();
        }
    }
}

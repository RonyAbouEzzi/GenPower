using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GenPower.Tests;

[CollectionDefinition("Monthly billing database", DisableParallelization = true)]
public sealed class MonthlyBillingDatabaseCollection;

[Collection("Monthly billing database")]
public sealed class MonthlyBillingIntegrationTests
{
    [RequiresReadingDatabases]
    public async Task Monthly_prices_change_new_invoices_but_preserve_issued_amounts_and_resident_month_uniqueness()
    {
        await using var db = new AdminDbContext(new DbContextOptionsBuilder<AdminDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB")!).Options);
        var id = Guid.NewGuid().ToString();
        var second = Guid.NewGuid().ToString();
        var period = BillingRules.CurrentPeriod;
        var actor = "billing-test-" + id;
        string[] customerIds = [id, second];
        var plan = new Plan { Id = id, Name = "Monthly price test", BillingType = "Metered", Amps = 5, PricePerKwh = .35m, IsActive = true };
        var generator = new Generator { Id = id, Name = "Monthly billing test", Location = "Beirut", CapacityAmps = 10, AllocatedAmps = 10, IsActive = true, Version = 1 };
        foreach (var customer in customerIds)
        {
            var subscription = new Subscription
            {
                Id = customer,
                CustomerId = customer,
                GeneratorId = id,
                PlanId = id,
                BillingType = "Metered",
                Amps = 5,
                Status = "Active",
                Version = 1,
                Plan = plan,
                Generator = generator,
                Customer = new() { Id = customer, FullName = "Monthly test resident", Email = customer + "@example.test", Phone = "70000000", Address = "Beirut", Version = 1 },
                Meter = new()
                {
                    Id = customer,
                    SubscriptionId = customer,
                    MeterNumber = "BILL-" + customer,
                    InitialReading = 1000,
                    LastReading = customer == id ? 1100 : 1000,
                    LastReadingPeriod = customer == id ? period : null,
                    Version = 1
                }
            };
            db.Subscriptions.Add(subscription);
        }
        try
        {
            await db.SaveChangesAsync();
            db.MeterReadings.Add(new()
            {
                Id = id,
                MeterId = id,
                SubscriptionId = id,
                CustomerId = id,
                Period = period,
                Value = 1100,
                PreviousValue = 1000,
                Status = "Confirmed",
                CreatedBy = actor,
                CreatedAt = DateTime.UtcNow,
                OcrStatus = "Manual verification",
                Version = 1
            });
            await db.SaveChangesAsync();
            var pricing = new MonthlyPricingService(db);
            var repo = new AdminRepository(db);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Billing:Currency"] = "USD" }).Build();
            var invoices = new InvoiceService(db, repo, new GenPower.Admin.Messaging.OutboxWriter(db), config, pricing);
            await pricing.SaveAsync(new()
            {
                PlanId = id,
                Period = period,
                Price = .40m
            }, actor, default);
            var firstInvoice = await invoices.IssueAsync(new()
            {
                SubscriptionId = id,
                Period = period
            }, actor, default);
            await Assert.ThrowsAsync<BusinessRuleException>(() => invoices.IssueAsync(new() { SubscriptionId = second, Period = period }, actor, default));
            await pricing.SaveAsync(new()
            {
                PlanId = id,
                Period = period,
                Price = .70m,
                Version = 1
            }, actor, default);
            plan.PricePerKwh = .90m;
            var lateMeter = await db.Meters.FindAsync(second);
            lateMeter!.LastReading = 1200;
            lateMeter.LastReadingPeriod = period;
            lateMeter.Version++;
            db.MeterReadings.Add(new()
            {
                Id = second,
                MeterId = second,
                SubscriptionId = second,
                CustomerId = second,
                Period = period,
                Value = 1200,
                PreviousValue = 1000,
                Status = "Confirmed",
                CreatedBy = actor,
                CreatedAt = DateTime.UtcNow,
                OcrStatus = "Manual verification",
                Version = 1
            });
            await db.SaveChangesAsync();
            var lateInvoice = await invoices.IssueAsync(new()
            {
                SubscriptionId = second,
                Period = period
            }, actor, default);
            var first = await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == firstInvoice);
            var late = await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == lateInvoice);
            Assert.Equal(40m, first.Total);
            Assert.Equal(.40m, first.UnitPrice);
            Assert.Equal(180m, late.Total);
            Assert.Equal(.90m, late.UnitPrice);
            var repeat = await invoices.GenerateAsync(new()
            {
                Period = period,
                CustomerId = id
            }, actor, default);
            Assert.Equal(0, repeat.Generated);
            Assert.Equal(1, repeat.AlreadyIssued);
            Assert.Equal(2, await db.Invoices.CountAsync(i => customerIds.Contains(i.CustomerId)));
            // Simulate a second subscription identifier: the resident/month database key still rejects it.
            var duplicate = new Invoice
            {
                Id = Guid.NewGuid().ToString(),
                SubscriptionId = Guid.NewGuid().ToString(),
                CustomerId = id,
                GeneratorId = id,
                Period = period,
                BillingType = "Metered",
                PlanName = plan.Name,
                Amps = 5,
                Total = 40,
                Currency = "USD",
                Status = "Issued",
                IssuedAt = DateTime.UtcNow,
                DueDate = DateTime.UtcNow.AddDays(15),
                Version = 1
            };
            db.Invoices.Add(duplicate);
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            db.Entry(duplicate).State = EntityState.Detached;
        }
        finally
        {
            await db.OutboxMessages.Where(m => m.Payload.Contains(id) || m.Payload.Contains(second)).ExecuteDeleteAsync();
            await db.AuditLogs.Where(a => a.Actor == actor).ExecuteDeleteAsync();
            await db.Invoices.Where(i => customerIds.Contains(i.CustomerId)).ExecuteDeleteAsync();
            await db.MeterReadings.Where(r => customerIds.Contains(r.CustomerId)).ExecuteDeleteAsync();
            await db.Meters.Where(m => customerIds.Contains(m.Id)).ExecuteDeleteAsync();
            await db.Subscriptions.Where(s => customerIds.Contains(s.Id)).ExecuteDeleteAsync();
            await db.Customers.Where(c => customerIds.Contains(c.Id)).ExecuteDeleteAsync();
            await db.PlanMonthlyPrices.Where(p => p.PlanId == id).ExecuteDeleteAsync();
            await db.Plans.Where(p => p.Id == id).ExecuteDeleteAsync();
            await db.Generators.Where(g => g.Id == id).ExecuteDeleteAsync();
        }
    }
}

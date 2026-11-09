using System.Security.Claims;
using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Tests;

[Collection("Monthly billing database")]
public sealed class ManagerScopeIntegrationTests
{
    [RequiresReadingDatabases]
    public async Task Owners_are_filtered_mutations_fail_closed_and_historical_invoices_keep_their_owner()
    {
        var options = new DbContextOptionsBuilder<AdminDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB")!).Options;
        var a = Guid.NewGuid().ToString();
        var b = Guid.NewGuid().ToString();
        var legacy = Guid.NewGuid().ToString();
        string[] ids = [a, b, legacy];
        await using var system = new AdminDbContext(options);
        ManagerScope Scope(string? owner, bool admin = false) => new(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(admin
                    ? [new Claim(ClaimTypes.Role, "Admin")]
                    : owner is null ? [] : [new Claim(ClaimTypes.Role, "Manager"), new Claim(ManagerScope.Claim, owner)], "Test"))
            }
        });
        try
        {
            foreach (var id in ids)
            {
                system.Generators.Add(new() { Id = id, ManagerId = id == legacy ? null : id, Name = "Scope " + id,
                    Location = "Beirut", CapacityAmps = 20, IsActive = true, Version = 1 });
                system.Plans.Add(new() { Id = id, ManagerId = id == legacy ? null : id, Name = "Plan " + id,
                    Amps = 5, BillingType = "Fixed", FixedMonthlyAmount = 50, IsActive = true });
            }
            system.Customers.Add(new() { Id = a, FullName = "Transferred resident", Email = a + "@example.test", Phone = "70000000", Address = "Beirut", Version = 1 });
            system.Subscriptions.Add(new() { Id = a, ManagerId = a, CustomerId = a, GeneratorId = a, PlanId = a,
                BillingType = "Fixed", Amps = 5, Status = "Active", Version = 1 });
            system.Invoices.Add(new() { Id = b, ManagerId = b, CustomerId = a, CustomerName = "Historical resident name",
                GeneratorId = b, SubscriptionId = a, Period = BillingRules.CurrentPeriod, BillingType = "Fixed", PlanName = "Previous owner plan",
                Amps = 5, FixedAmount = 50, Total = 50, PaidAmount = 0, Currency = "USD", Status = "Issued",
                IssuedAt = DateTime.UtcNow, DueDate = DateTime.UtcNow.AddDays(7), Version = 1 });
            await system.SaveChangesAsync();

            await using (var owner = new AdminDbContext(options, Scope(a)))
            {
                Assert.Equal(a, Assert.Single(await owner.Generators.Where(g => ids.Contains(g.Id)).ToListAsync()).Id);
                Assert.Equal(a, Assert.Single(await owner.Plans.Where(p => ids.Contains(p.Id)).ToListAsync()).Id);
                Assert.True(await owner.Customers.AnyAsync(c => c.Id == a));
                Assert.False(await owner.Invoices.AnyAsync(i => i.Id == b));
                var foreign = new Generator { Id = b, ManagerId = b, Name = "Forged" };
                owner.Attach(foreign);
                owner.Entry(foreign).Property(g => g.Name).IsModified = true;
                await Assert.ThrowsAsync<BusinessRuleException>(() => owner.SaveChangesAsync());
            }
            await using (var formerOwner = new AdminDbContext(options, Scope(b)))
            {
                Assert.False(await formerOwner.Subscriptions.AnyAsync(s => s.Id == a));
                Assert.False(await formerOwner.Customers.AnyAsync(c => c.Id == a));
                Assert.Equal("Historical resident name", (await formerOwner.Invoices.SingleAsync(i => i.Id == b)).CustomerName);
            }
            await using (var anonymous = new AdminDbContext(options, Scope(null)))
                Assert.Empty(await anonymous.Generators.Where(g => ids.Contains(g.Id)).ToListAsync());
            await using (var admin = new AdminDbContext(options, Scope(null, admin: true)))
                Assert.Equal(3, await admin.Generators.CountAsync(g => ids.Contains(g.Id)));
            Assert.Equal("Scope " + b, (await system.Generators.AsNoTracking().SingleAsync(g => g.Id == b)).Name);
        }
        finally
        {
            await system.Invoices.Where(i => i.Id == b).ExecuteDeleteAsync();
            await system.Subscriptions.Where(s => s.Id == a).ExecuteDeleteAsync();
            await system.Customers.Where(c => c.Id == a).ExecuteDeleteAsync();
            await system.Plans.Where(p => ids.Contains(p.Id)).ExecuteDeleteAsync();
            await system.Generators.Where(g => ids.Contains(g.Id)).ExecuteDeleteAsync();
        }
    }
}

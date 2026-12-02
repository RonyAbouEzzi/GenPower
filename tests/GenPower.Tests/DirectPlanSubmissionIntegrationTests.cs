using GenPower.Client.Data;
using GenPower.Client.Models.Entities;
using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Tests;

[Collection("Monthly billing database")]
public sealed class DirectPlanSubmissionIntegrationTests
{
    [RequiresReadingDatabases]
    public async Task Direct_submit_saves_one_request_and_message_and_rejects_a_second_or_foreign_request()
    {
        await using var fixture = await Fixture.CreateAsync();
        await using (var db = fixture.Db())
        {
            await Service(db).SaveAndSubmitAsync(fixture.Id, fixture.Model(), default);
        }
        string requestId;
        await using (var db = fixture.Db())
        {
            var request = Assert.Single(await db.PlanChangeRequests.Where(r => r.CustomerId == fixture.Id).ToListAsync());
            requestId = request.Id;
            Assert.Equal("Submitted", request.Status);
            Assert.Equal("Subscribe", request.Action);
            Assert.Equal(fixture.Id, request.ActiveSubmissionKey);
            Assert.NotNull(request.SubmittedAt);
            Assert.Single(await db.OutboxMessages.Where(m => m.Payload.Contains(requestId)).ToListAsync());
            await Assert.ThrowsAsync<BusinessRuleException>(() => Service(db).SaveAndSubmitAsync(fixture.Id, fixture.Model(), default));
        }
        await using (var db = fixture.Db())
        {
            var forged = fixture.Model(); forged.Id = requestId;
            await Assert.ThrowsAsync<BusinessRuleException>(() => Service(db).SaveAndSubmitAsync(fixture.Other, forged, default));
        }
        await using (var db = fixture.Db())
        {
            Assert.Equal(1, await db.PlanChangeRequests.CountAsync(r => r.CustomerId == fixture.Id));
            Assert.False(await db.PlanChangeRequests.AnyAsync(r => r.CustomerId == fixture.Other));
            Assert.Equal(1, await db.OutboxMessages.CountAsync(m => m.Payload.Contains(requestId)));
        }
    }

    [RequiresReadingDatabases]
    public async Task Saved_draft_submits_from_review_without_creating_another_request()
    {
        await using var fixture = await Fixture.CreateAsync();
        string requestId;
        await using (var db = fixture.Db())
        {
            await Service(db).SaveDraftAsync(fixture.Id, fixture.Model(), default);
            requestId = (await db.PlanChangeRequests.SingleAsync(r => r.CustomerId == fixture.Id)).Id;
            Assert.Empty(await db.OutboxMessages.Where(m => m.Payload.Contains(requestId)).ToListAsync());
        }
        await using (var db = fixture.Db())
        {
            var model = fixture.Model(); model.Id = requestId; model.Reason = "Edited before submitting";
            await Service(db).SaveAndSubmitAsync(fixture.Id, model, default);
        }
        await using (var db = fixture.Db())
        {
            var request = Assert.Single(await db.PlanChangeRequests.Where(r => r.CustomerId == fixture.Id).ToListAsync());
            Assert.Equal(requestId, request.Id);
            Assert.Equal("Submitted", request.Status);
            Assert.Equal("Edited before submitting", request.Reason);
            Assert.Single(await db.OutboxMessages.Where(m => m.Payload.Contains(requestId)).ToListAsync());
        }
    }

    [RequiresReadingDatabases]
    public async Task Concurrent_direct_submissions_cannot_create_two_pending_requests()
    {
        await using var fixture = await Fixture.CreateAsync();
        async Task<bool> Submit()
        {
            await using var db = fixture.Db();
            try { await Service(db).SaveAndSubmitAsync(fixture.Id, fixture.Model(), default); return true; }
            catch (BusinessRuleException) { return false; }
        }
        var results = await Task.WhenAll(Submit(), Submit());
        Assert.Equal(1, results.Count(result => result));
        await using var verify = fixture.Db();
        var request = Assert.Single(await verify.PlanChangeRequests.Where(r => r.CustomerId == fixture.Id).ToListAsync());
        Assert.Equal("Submitted", request.Status);
        Assert.Single(await verify.OutboxMessages.Where(m => m.Payload.Contains(request.Id)).ToListAsync());
    }

    private static ResidentService Service(ClientDbContext db) => new(db, new ClientRepository(db), new GenPower.Client.Messaging.OutboxWriter(db), null!);
    private sealed class Fixture : IAsyncDisposable
    {
        public string Id { get; } = Guid.NewGuid().ToString();
        public string Other { get; } = Guid.NewGuid().ToString();
        private readonly DbContextOptions<ClientDbContext> options = new DbContextOptionsBuilder<ClientDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_CLIENT_DB")!).Options;
        public ClientDbContext Db() => new(options);
        public RequestViewModel Model() => new() { GeneratorId = Id, RequestedPlanId = Id, BillingType = "Fixed" };
        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture(); await using var db = fixture.Db();
            foreach (var id in new[] { fixture.Id, fixture.Other })
                db.CustomerProfiles.Add(new() { Id = id, FullName = "Direct submit test", Phone = "70000000", Address = "Test location", Latitude = 33.89, Longitude = 35.5, Version = 1 });
            db.AreaCopies.Add(new() { Id = fixture.Id, Name = "Test coverage", Latitude = 33.89, Longitude = 35.5, RadiusMeters = 1000, IsActive = true });
            db.GeneratorCopies.Add(new() { Id = fixture.Id, Name = "Test generator", Location = "Test location", ManagerId = fixture.Id, ManagerName = "Test owner", CapacityAmps = 100, AvailableAmps = 100, IsActive = true });
            db.GeneratorAreaCopies.Add(new() { GeneratorId = fixture.Id, AreaId = fixture.Id });
            db.PlanCopies.Add(new() { Id = fixture.Id, Name = "Test plan", ManagerId = fixture.Id, GeneratorId = fixture.Id, BillingType = "Fixed", Amps = 5, FixedMonthlyAmount = 50, Maintenance = 5, IsActive = true });
            await db.SaveChangesAsync(); return fixture;
        }
        public async ValueTask DisposeAsync()
        {
            await using var db = Db();
            var ids = await db.OutboxMessages.Where(m => m.Payload.Contains(Id) || m.Payload.Contains(Other)).Select(m => m.Id).ToListAsync();
            await db.MessageLogs.Where(m => ids.Contains(m.MessageId!)).ExecuteDeleteAsync();
            await db.OutboxMessages.Where(m => ids.Contains(m.Id)).ExecuteDeleteAsync();
            await db.PlanChangeRequests.Where(r => r.CustomerId == Id || r.CustomerId == Other).ExecuteDeleteAsync();
            await db.GeneratorAreaCopies.Where(g => g.GeneratorId == Id).ExecuteDeleteAsync();
            await db.PlanCopies.Where(p => p.Id == Id).ExecuteDeleteAsync();
            await db.GeneratorCopies.Where(g => g.Id == Id).ExecuteDeleteAsync();
            await db.AreaCopies.Where(a => a.Id == Id).ExecuteDeleteAsync();
            await db.CustomerProfiles.Where(c => c.Id == Id || c.Id == Other).ExecuteDeleteAsync();
        }
    }
}

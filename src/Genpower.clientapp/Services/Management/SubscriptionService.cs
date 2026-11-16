using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.Messaging;
using GenPower.Admin.ViewModels;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed class SubscriptionService(AdminDbContext db, IAdminRepository repo, [FromKeyedServices("Management")] IOutbox outbox)
{
    public async Task AssignAsync(AssignmentViewModel m, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.CatalogueStates.FromSqlRaw("SELECT * FROM catalogue_states WHERE Id=1 FOR UPDATE").ToListAsync(ct);
        await ActivateAsync(m, actor, null, ct);
        await repo.SaveAsync(ct);
        await new CatalogueService(db, repo, outbox).PublishCatalogueAsync(ct);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }
    private async Task<Customer> LockCustomerAsync(string id, CancellationToken ct) =>
        (await db.Customers.FromSqlInterpolated($"SELECT * FROM customers WHERE Id={id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault()
        ?? throw new BusinessRuleException("Customer has not synchronized yet.");
    private async Task ActivateAsync(AssignmentViewModel m, string actor, string? correlation, CancellationToken ct)
    {
        var generator = await repo.LockGeneratorAsync(m.GeneratorId, ct);
        await db.Entry(generator).ReloadAsync(ct);
        var customer = await LockCustomerAsync(m.CustomerId, ct);
        var subscription = (await db.Subscriptions.FromSqlInterpolated($"SELECT * FROM subscriptions WHERE CustomerId={m.CustomerId} FOR UPDATE").IgnoreQueryFilters().ToListAsync(ct)).SingleOrDefault();
        if (subscription is not null)
            await db.Entry(subscription).ReloadAsync(ct);
        if (subscription?.Status == "Active")
            throw new BusinessRuleException("This customer already has an active subscription.");
        var plan = await db.Plans.FindAsync([m.PlanId], ct) ?? throw new BusinessRuleException("Plan not found.");
        if (!generator.IsActive || !plan.IsActive)
            throw new BusinessRuleException("Choose an active generator and plan.");
        await new OwnershipRules(db).CheckAssignmentAsync(generator, plan, customer, ct);
        BillingRules.CheckCapacity(generator.CapacityAmps, generator.AllocatedAmps, plan.Amps);
        if (subscription is null)
        {
            subscription = new()
            {
                Id = Guid.NewGuid().ToString(),
                CustomerId = customer.Id,
                Version = 0
            };
            db.Subscriptions.Add(subscription);
        }
        else if (subscription.Status != "Cancelled")
            throw new BusinessRuleException("This subscription cannot be reactivated.");
        if (subscription.ManagerId != generator.ManagerId && correlation is not null)
            db.AllowSubscriptionTransfer(subscription.Id);
        subscription.ManagerId = generator.ManagerId;
        subscription.PlanId = plan.Id;
        subscription.Plan = plan;
        subscription.GeneratorId = generator.Id;
        subscription.Generator = generator;
        subscription.BillingType = plan.BillingType;
        subscription.Amps = plan.Amps;
        subscription.Status = "Active";
        subscription.Version++;
        await ConfigureMeterAsync(subscription, m.MeterNumber, m.InitialReading, ct);
        generator.AllocatedAmps += plan.Amps;
        generator.Version++;
        outbox.Add(SnapshotFactory.Subscription(subscription), correlation);
        Audit(actor, "SubscriptionActivated", subscription.Id, plan.Name);
    }
    private async Task ConfigureMeterAsync(Subscription subscription, string? supplied, decimal initialReading, CancellationToken ct)
    {
        subscription.Meter = await db.Meters.SingleOrDefaultAsync(m => m.SubscriptionId == subscription.Id, ct);
        if (subscription.BillingType == "Fixed")
            return; // Keep old meter records for their reading history and number ownership.
        var number = supplied?.Trim().ToUpperInvariant();
        if (subscription.Meter is { } existing)
        {
            if (!string.IsNullOrWhiteSpace(number) && number != existing.MeterNumber)
                throw new BusinessRuleException("This resident already owns a meter. Keep its meter number to preserve reading history.");
            return;
        }
        if (string.IsNullOrWhiteSpace(number))
            throw new BusinessRuleException("A metered subscription requires a meter number.");
        if (number.Length > 80 || initialReading < 0 || initialReading > 99999999999m)
            throw new BusinessRuleException("Enter a valid meter number and starting reading.");
        if (await db.Meters.AnyAsync(m => m.MeterNumber == number, ct))
            throw new BusinessRuleException("That meter number is already assigned.");
        var meter = new Meter
        {
            Id = Guid.NewGuid().ToString(),
            SubscriptionId = subscription.Id,
            MeterNumber = number,
            InitialReading = initialReading,
            LastReading = initialReading,
            Version = 1
        };
        db.Meters.Add(meter);
        subscription.Meter = meter;
    }
    public async Task<string> DecideAsync(DecisionViewModel m, string actor, CancellationToken ct)
    {
        if (m.Outcome is not ("Approved" or "Rejected") || m.Reason?.Length > 500)
            throw new BusinessRuleException("Choose a valid decision. The optional reason cannot exceed 500 characters.");
        var info = await db.PlanChangeRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == m.Id, ct)
            ?? throw new BusinessRuleException("Request not found.");
        if (info.Status != "Pending")
            throw new BusinessRuleException("This request has already been decided.");
        if (m.Outcome == "Rejected")
        {
            await using var rejectedTx = await db.Database.BeginTransactionAsync(ct);
            var rejected = await LockRequestAsync(info.Id, ct);
            Complete(rejected, "Rejected", m.Reason, actor);
            await repo.SaveAsync(ct);
            await rejectedTx.CommitAsync(ct);
            return "Rejected";
        }
        var current = await db.Subscriptions.AsNoTracking().SingleOrDefaultAsync(s => s.CustomerId == info.CustomerId, ct);
        if (info.Action == "Cancel")
            return await CancelAsync(info, current, m, actor, ct);
        if (current?.Status == "Active")
            return await ReplaceAsync(info, current, m, actor, ct);
        if (info.Action == "Change" && info.SubscriptionId is not null)
            throw new BusinessRuleException("The active plan changed. Reject this request and ask the resident to apply again.");
        var selectedGenerator = info.GeneratorId ?? m.GeneratorId;
        if (info.GeneratorId is not null && !string.IsNullOrWhiteSpace(m.GeneratorId) && m.GeneratorId != info.GeneratorId)
            throw new BusinessRuleException("Approve the generator selected by the resident.");
        if (string.IsNullOrWhiteSpace(selectedGenerator))
            throw new BusinessRuleException("Choose a generator to activate the selected plan.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.CatalogueStates.FromSqlRaw("SELECT * FROM catalogue_states WHERE Id=1 FOR UPDATE").ToListAsync(ct);
        await ActivateAsync(new()
        {
            CustomerId = info.CustomerId,
            PlanId = info.RequestedPlanId,
            GeneratorId = selectedGenerator,
            MeterNumber = m.MeterNumber,
            InitialReading = m.InitialReading
        }, actor, info.Id, ct);
        var request = await LockRequestAsync(info.Id, ct);
        Complete(request, "Approved", m.Reason, actor);
        await repo.SaveAsync(ct);
        await new CatalogueService(db, repo, outbox).PublishCatalogueAsync(ct);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return "Approved";
    }
    private async Task<string> ReplaceAsync(PlanChangeRequest info, Subscription current, DecisionViewModel m, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.CatalogueStates.FromSqlRaw("SELECT * FROM catalogue_states WHERE Id=1 FOR UPDATE").ToListAsync(ct);
        var generator = await repo.LockGeneratorAsync(current.GeneratorId, ct);
        await db.Entry(generator).ReloadAsync(ct);
        await LockCustomerAsync(info.CustomerId, ct);
        var subscription = await repo.LockSubscriptionAsync(current.Id, ct);
        await db.Entry(subscription).ReloadAsync(ct);
        var request = await LockRequestAsync(info.Id, ct);
        if (subscription.Status != "Active" || (request.SubscriptionId is not null && request.SubscriptionId != subscription.Id))
            throw new BusinessRuleException("The active subscription changed. Review this request again.");
        var plan = await db.Plans.FindAsync([request.RequestedPlanId], ct);
        if (plan is null || !plan.IsActive || !generator.IsActive)
        {
            Complete(request, "Rejected", "Requested plan or generator is no longer available.", actor);
        }
        else if (generator.AllocatedAmps + plan.Amps - subscription.Amps > generator.CapacityAmps)
        {
            Complete(request, "Rejected", "Generator has insufficient available amperage.", actor);
        }
        else
        {
            var customer = await db.Customers.FindAsync([subscription.CustomerId], ct) ?? throw new BusinessRuleException("Resident not found.");
            await new OwnershipRules(db).CheckAssignmentAsync(generator, plan, customer, ct);
            var delta = plan.Amps - subscription.Amps;
            BillingRules.CheckCapacity(generator.CapacityAmps, generator.AllocatedAmps, delta);
            subscription.PlanId = plan.Id;
            subscription.Plan = plan;
            subscription.Amps = plan.Amps;
            subscription.BillingType = plan.BillingType;
            subscription.Generator = generator;
            subscription.Version++;
            await ConfigureMeterAsync(subscription, m.MeterNumber, m.InitialReading, ct);
            generator.AllocatedAmps += delta;
            generator.Version++;
            outbox.Add(SnapshotFactory.Subscription(subscription), request.Id);
            Complete(request, "Approved", m.Reason, actor);
        }
        await repo.SaveAsync(ct);
        await new CatalogueService(db, repo, outbox).PublishCatalogueAsync(ct);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return request.Status;
    }
    private async Task<string> CancelAsync(PlanChangeRequest info, Subscription? current, DecisionViewModel m, string actor, CancellationToken ct)
    {
        if (current is null || current.Id != info.SubscriptionId)
            throw new BusinessRuleException("Subscription not found.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.CatalogueStates.FromSqlRaw("SELECT * FROM catalogue_states WHERE Id=1 FOR UPDATE").ToListAsync(ct);
        var generator = await repo.LockGeneratorAsync(current.GeneratorId, ct);
        await db.Entry(generator).ReloadAsync(ct);
        await LockCustomerAsync(info.CustomerId, ct);
        var subscription = await repo.LockSubscriptionAsync(current.Id, ct);
        await db.Entry(subscription).ReloadAsync(ct);
        var request = await LockRequestAsync(info.Id, ct);
        if (subscription.Status != "Active" || subscription.PlanId != request.RequestedPlanId)
            throw new BusinessRuleException("This plan changed or is already cancelled. Review the request again.");
        BillingRules.CheckCapacity(generator.CapacityAmps, generator.AllocatedAmps, -subscription.Amps);
        generator.AllocatedAmps -= subscription.Amps;
        generator.Version++;
        subscription.Status = "Cancelled";
        subscription.Version++;
        subscription.Generator = generator;
        subscription.Plan = await db.Plans.FindAsync([subscription.PlanId], ct) ?? throw new BusinessRuleException("Plan not found.");
        subscription.Meter = await db.Meters.SingleOrDefaultAsync(x => x.SubscriptionId == subscription.Id, ct);
        outbox.Add(SnapshotFactory.Subscription(subscription), request.Id);
        Complete(request, "Approved", m.Reason, actor);
        await repo.SaveAsync(ct);
        await new CatalogueService(db, repo, outbox).PublishCatalogueAsync(ct);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return "Approved";
    }
    private async Task<PlanChangeRequest> LockRequestAsync(string id, CancellationToken ct)
    {
        var request = (await db.PlanChangeRequests.FromSqlInterpolated($"SELECT * FROM plan_change_requests WHERE Id={id} FOR UPDATE").ToListAsync(ct)).Single();
        await db.Entry(request).ReloadAsync(ct);
        if (request.Status != "Pending")
            throw new BusinessRuleException("This request has already been decided.");
        return request;
    }
    private void Complete(PlanChangeRequest request, string outcome, string? reason, string actor)
    {
        request.Status = outcome;
        request.DecisionReason = string.IsNullOrWhiteSpace(reason) ? $"Request {outcome.ToLowerInvariant()}." : reason.Trim();
        request.DecidedAt = DateTime.UtcNow;
        request.Version++;
        outbox.Add(new PlanChangeDecided(request.Id, request.CustomerId, outcome, request.DecisionReason, request.DecidedAt.Value, request.Version), request.Id);
        Audit(actor, request.Action + outcome, request.Id, request.DecisionReason);
    }
    private void Audit(string actor, string action, string id, string detail) => db.AuditLogs.Add(new() { Actor = actor, Action = action, EntityId = id, Detail = detail, CreatedAt = DateTime.UtcNow });
}

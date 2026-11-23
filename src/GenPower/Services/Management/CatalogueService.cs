using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.Messaging;
using GenPower.Admin.ViewModels;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed class CatalogueService(AdminDbContext db, IAdminRepository repo, [FromKeyedServices("Management")] IOutbox outbox)
{
    public async Task SaveGeneratorAsync(GeneratorViewModel m, string actor, CancellationToken ct)
    {
        if (m.FuelLitres.HasValue && (!m.TankLitres.HasValue || m.FuelLitres > m.TankLitres))
            throw new BusinessRuleException("Enter a tank capacity and a fuel level within that capacity.");
        if (new[] { m.TankLitres, m.FuelLitres, m.BurnLitresPerHour }
            .Any(value => value.HasValue && decimal.Round(value.Value, 3) != value))
            throw new BusinessRuleException("Fuel measurements support up to three decimal places.");
        var manager = await new OwnershipRules(db).ResolveManagerAsync(m.ManagerId, ct);
        var areas = m.AreaIds.Distinct().ToList();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockCatalogueAsync(ct);
        if (manager is not null && (areas.Count == 0 || await db.Areas.CountAsync(a => areas.Contains(a.Id) && a.IsActive && a.ManagerId == manager && a.Latitude != null && a.Longitude != null && a.RadiusMeters != null, ct) != areas.Count))
            throw new BusinessRuleException("Select active service areas assigned to this generator's Manager.");
        var g = m.Id is null ? new Generator { Id = Guid.NewGuid().ToString(), Version = 1 } : await repo.LockGeneratorAsync(m.Id, ct);
        if (m.Id is not null && g.Version != m.Version)
            throw new BusinessRuleException("This generator changed. Reload and try again.");
        if (m.Id is not null && g.ManagerId != manager && (await db.Subscriptions.IgnoreQueryFilters().AnyAsync(s => s.GeneratorId == g.Id, ct) || await db.PlanChangeRequests.IgnoreQueryFilters().AnyAsync(r => r.GeneratorId == g.Id, ct)))
            throw new BusinessRuleException("A generator with subscriber history cannot change owners.");
        var currentAreaIds = await db.GeneratorCoverages.Where(c => c.GeneratorId == g.Id).Select(c => c.AreaId).ToListAsync(ct);
        if (!currentAreaIds.ToHashSet().SetEquals(areas))
        {
            var residents = await (from subscription in db.Subscriptions.IgnoreQueryFilters()
                                   join customer in db.Customers.IgnoreQueryFilters() on subscription.CustomerId equals customer.Id
                                   where subscription.GeneratorId == g.Id && subscription.Status == "Active"
                                   select customer).ToListAsync(ct);
            var circles = await db.Areas.Where(a => areas.Contains(a.Id) && a.IsActive && a.ManagerId == manager).ToListAsync(ct);
            if (residents.Any(customer => !circles.Any(area => Geography.Contains(area.Latitude, area.Longitude, area.RadiusMeters, customer.Latitude, customer.Longitude))))
                throw new BusinessRuleException("Keep every active subscriber inside this generator's map coverage.");
        }
        BillingRules.CheckCapacity(m.CapacityAmps, g.AllocatedAmps, 0);
        if (!m.IsActive && g.AllocatedAmps > 0)
            throw new BusinessRuleException("An allocated generator cannot be archived.");
        var now = DateTime.UtcNow;
        var ownerChanged = g.ManagerId != manager;
        if (m.RecordFuelReading || g.FuelLitres != m.FuelLitres || ownerChanged)
            g.RuntimeFuelLitres = null;
        else if (g.FuelTrackingSinceUtc.HasValue && g.EstimatedFuelAt(now) is decimal fuel)
            g.RuntimeFuelLitres = decimal.Round(fuel, 6);
        if (g.FuelTrackingSinceUtc.HasValue)
            g.FuelTrackingSinceUtc = m.IsActive && !ownerChanged && m.FuelLitres > 0 && m.BurnLitresPerHour > 0 ? now : null;

        g.ManagerId = manager;
        g.Name = m.Name.Trim();
        g.Location = m.Location.Trim();
        g.TankLitres = m.TankLitres;
        g.FuelLitres = m.FuelLitres;
        g.BurnLitresPerHour = m.BurnLitresPerHour;
        g.CapacityAmps = m.CapacityAmps;
        g.IsActive = m.IsActive;
        if (m.Id is null)
            db.Generators.Add(g);
        else
            g.Version++;
        await repo.SaveAsync(ct);
        await db.GeneratorCoverages.Where(c => c.GeneratorId == g.Id).ExecuteDeleteAsync(ct);
        foreach (var area in areas)
            db.GeneratorCoverages.Add(new()
            {
                GeneratorId = g.Id,
                AreaId = area
            });
        foreach (var s in await db.Subscriptions.Include(x => x.Plan).Include(x => x.Meter).Where(x => x.GeneratorId == g.Id).ToListAsync(ct))
        {
            s.Generator = g;
            s.Version++;
            outbox.Add(SnapshotFactory.Subscription(s));
        }
        Audit(actor, "GeneratorSaved", g.Id, g.Name);
        await repo.SaveAsync(ct);
        await PublishCatalogueAsync(ct);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task SetFuelTrackingAsync(string id, long version, bool start, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var generator = await repo.LockGeneratorAsync(id, ct);
        if (generator.FuelTrackingSinceUtc.HasValue == start)
            return;
        if (generator.Version != version)
            throw new BusinessRuleException("This generator changed. Reload and try again.");

        var now = DateTime.UtcNow;
        var fuel = generator.EstimatedFuelAt(now);
        if (start && (!generator.IsActive || fuel is not > 0 || generator.BurnLitresPerHour is not > 0))
            throw new BusinessRuleException("Record a fuel level and hourly fuel use for an active generator before starting tracking.");
        if (!start && fuel is decimal remaining)
            generator.RuntimeFuelLitres = decimal.Round(remaining, 6);

        generator.FuelTrackingSinceUtc = start ? now : null;
        generator.Version++;
        Audit(actor, start ? "GeneratorFuelTrackingStarted" : "GeneratorFuelTrackingPaused", id, generator.Name);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task DeleteGeneratorAsync(string id, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockCatalogueAsync(ct);
        var g = await repo.LockGeneratorAsync(id, ct);
        if (await db.Subscriptions.IgnoreQueryFilters().AnyAsync(s => s.GeneratorId == id, ct) || await db.PlanChangeRequests.IgnoreQueryFilters().AnyAsync(r => r.GeneratorId == id, ct))
            throw new BusinessRuleException("Referenced generators must be archived.");
        db.Generators.Remove(g);
        Audit(actor, "GeneratorDeleted", id, g.Name);
        await repo.SaveAsync(ct);
        await PublishCatalogueAsync(ct);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task SavePlanAsync(PlanViewModel m, string actor, CancellationToken ct)
    {
        if (!PlanImageUrls.IsAllowed(m.ImageUrl))
            throw new BusinessRuleException("Enter a full HTTPS image URL without a username or password, or leave it blank.");
        var manager = await new OwnershipRules(db).ResolveManagerAsync(m.ManagerId, ct);
        if (m.BillingType == "Metered" && (m.PricePerKwh is null || m.PricePerKwh <= 0 || m.FixedMonthlyAmount is not null) || m.BillingType == "Fixed" && (m.FixedMonthlyAmount is null || m.FixedMonthlyAmount <= 0 || m.PricePerKwh is not null))
            throw new BusinessRuleException("Select one billing method with its applicable price.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockCatalogueAsync(ct);
        var p = m.Id is null ? new Plan { Id = Guid.NewGuid().ToString() } : (await db.Plans.FromSqlInterpolated($"SELECT * FROM plans WHERE Id={m.Id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Plan not found.");
        if (m.Id is not null && p.Version != m.Version)
            throw new BusinessRuleException("This plan changed. Reload before saving its prices.");
        if (m.Maintenance < 0 || m.Maintenance > 1000000 || decimal.Round(m.Maintenance, 2) != m.Maintenance)
            throw new BusinessRuleException("Maintenance must be between 0 and 1,000,000 USD, with at most two decimal places.");
        if (m.Id is not null && (await db.Subscriptions.IgnoreQueryFilters().AnyAsync(s => s.PlanId == p.Id, ct) || await db.PlanChangeRequests.IgnoreQueryFilters().AnyAsync(r => r.RequestedPlanId == p.Id, ct) || await db.PlanMonthlyPrices.IgnoreQueryFilters().AnyAsync(x => x.PlanId == p.Id, ct)) && (p.ManagerId != manager || p.Amps != m.Amps || p.BillingType != m.BillingType))
            throw new BusinessRuleException("Create a new plan to change the owner, amperage or billing type of a referenced plan.");
        p.ManagerId = manager;
        p.Name = m.Name.Trim();
        p.ImageUrl = PlanImageUrls.Normalize(m.ImageUrl);
        p.Amps = m.Amps;
        p.BillingType = m.BillingType;
        p.PricePerKwh = m.PricePerKwh;
        p.FixedMonthlyAmount = m.FixedMonthlyAmount;
        p.IsActive = m.IsActive;
        p.Maintenance = m.Maintenance;
        if (m.Id is not null)
            p.Version++;
        if (m.Id is null)
            db.Plans.Add(p);
        Audit(actor, "PlanSaved", p.Id, p.Name);
        await repo.SaveAsync(ct);
        foreach (var s in await db.Subscriptions.Include(x => x.Generator).Include(x => x.Meter).Where(x => x.PlanId == p.Id).ToListAsync(ct))
        {
            s.Plan = p;
            s.Version++;
            outbox.Add(SnapshotFactory.Subscription(s));
        }
        await repo.SaveAsync(ct);
        await PublishCatalogueAsync(ct);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task DeletePlanAsync(string id, string actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockCatalogueAsync(ct);
        var p = await db.Plans.FindAsync([id], ct) ?? throw new BusinessRuleException("Plan not found.");
        if (await db.Subscriptions.IgnoreQueryFilters().AnyAsync(s => s.PlanId == id, ct) || await db.PlanChangeRequests.IgnoreQueryFilters().AnyAsync(r => r.RequestedPlanId == id, ct) || await db.PlanMonthlyPrices.IgnoreQueryFilters().AnyAsync(x => x.PlanId == id, ct))
            throw new BusinessRuleException("Referenced plans must be archived instead of deleted.");
        db.Plans.Remove(p);
        Audit(actor, "PlanDeleted", id, p.Name);
        await repo.SaveAsync(ct);
        await PublishCatalogueAsync(ct);
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }
    private async Task LockCatalogueAsync(CancellationToken ct) => await db.CatalogueStates.FromSqlRaw("SELECT * FROM catalogue_states WHERE Id=1 FOR UPDATE").ToListAsync(ct);
    public async Task PublishCatalogueAsync(CancellationToken ct)
    {
        var state = (await db.CatalogueStates.FromSqlRaw("SELECT * FROM catalogue_states WHERE Id=1 FOR UPDATE").ToListAsync(ct)).Single();
        state.Version++;
        // This deliberately publishes the complete PUBLIC catalogue. No customer or financial fields are included.
        var plans = await db.Plans.IgnoreQueryFilters().AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct);
        var areas = await db.Areas.IgnoreQueryFilters().AsNoTracking().Where(a => a.ManagerId != null).OrderBy(a => a.Name).ToListAsync(ct);
        var generators = await db.Generators.IgnoreQueryFilters().AsNoTracking().OrderBy(g => g.Name).ToListAsync(ct);
        var coverage = await db.GeneratorCoverages.AsNoTracking().ToListAsync(ct);
        var owners = await db.Users.AsNoTracking().Select(u => new { u.Id, u.DisplayName }).ToDictionaryAsync(u => u.Id, u => u.DisplayName ?? "Generator owner", ct);
        outbox.Add(new PlanCatalogueUpdated(state.Version, plans.Select(SnapshotFactory.Plan).ToArray(), areas.Select(a => new AreaSnapshot(a.Id, a.Name, a.IsActive, a.Latitude, a.Longitude, a.RadiusMeters)).ToArray(), generators.Select(g => new GeneratorSnapshot(g.Id, g.Name, g.Location, g.ManagerId, g.ManagerId is null ? "Unassigned" : owners.GetValueOrDefault(g.ManagerId, "Generator owner"), g.CapacityAmps, g.CapacityAmps - g.AllocatedAmps, g.IsActive, coverage.Where(c => c.GeneratorId == g.Id).Select(c => c.AreaId).ToArray())).ToArray()));
    }
    private void Audit(string actor, string action, string id, string detail) => db.AuditLogs.Add(new() { Actor = actor, Action = action, EntityId = id, Detail = detail, CreatedAt = DateTime.UtcNow });
}

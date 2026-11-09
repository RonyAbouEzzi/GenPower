using GenPower.Contracts;
using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed class AreaService(AdminDbContext db, CatalogueService catalogue)
{
    public Task<List<Area>> ListAsync(CancellationToken ct) => db.Areas.AsNoTracking().OrderBy(a => a.Name).ToListAsync(ct);
    public Task<Area?> FindAsync(string id, CancellationToken ct) => db.Areas.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct);
    public async Task SaveAsync(AreaForm model, string actor, CancellationToken ct)
    {
        if (!Geography.ValidCircle(model.Latitude, model.Longitude, model.RadiusMeters))
            throw new BusinessRuleException("Choose a location on the map and a coverage radius between 1 and 100,000 meters.");
        var manager = await new OwnershipRules(db).ResolveManagerAsync(model.ManagerId, ct);
        if (manager is null)
            throw new BusinessRuleException("Assign this service area to a Manager.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Generator coverage changes use this same first lock, so ownership cannot change between validation and save.
        await db.CatalogueStates.FromSqlRaw("SELECT * FROM catalogue_states WHERE Id=1 FOR UPDATE").ToListAsync(ct);
        var area = model.Id is null ? new Area { Id = Guid.NewGuid().ToString(), Version = 0 } :
            (await db.Areas.FromSqlInterpolated($"SELECT * FROM areas WHERE Id={model.Id} FOR UPDATE").ToListAsync(ct)).SingleOrDefault()
            ?? throw new BusinessRuleException("Service area not found.");
        if (model.Id is not null && area.Version != model.Version)
            throw new BusinessRuleException("This area changed. Reload before saving.");
        var name = string.IsNullOrWhiteSpace(model.Name) ? FormattableString.Invariant($"Coverage at {model.Latitude:F5}, {model.Longitude:F5}") : model.Name.Trim();
        if (await db.Areas.IgnoreQueryFilters().AnyAsync(a => a.Id != area.Id && a.ManagerId == manager && a.Name == name, ct))
            throw new BusinessRuleException("A service area with this name already exists.");
        if (await db.GeneratorCoverages.AnyAsync(c => c.AreaId == area.Id && db.Generators.IgnoreQueryFilters().Any(g => g.Id == c.GeneratorId && g.ManagerId != manager), ct))
            throw new BusinessRuleException("This area is used by another owner's generator. Keep its current Manager while that coverage exists.");
        var residents = await (from subscription in db.Subscriptions.IgnoreQueryFilters()
                               join customer in db.Customers.IgnoreQueryFilters() on subscription.CustomerId equals customer.Id
                               where subscription.Status == "Active" && db.GeneratorCoverages.Any(c => c.GeneratorId == subscription.GeneratorId && c.AreaId == area.Id)
                               select new
                               {
                                   subscription.GeneratorId,
                                   customer.Latitude,
                                   customer.Longitude
                               }).ToListAsync(ct);
        var changed = area.Latitude != model.Latitude || area.Longitude != model.Longitude || area.RadiusMeters != model.RadiusMeters || area.IsActive != model.IsActive;
        if (changed && residents.Count > 0)
        {
            var alternatives = await (from coverage in db.GeneratorCoverages
                                      join other in db.Areas.IgnoreQueryFilters() on coverage.AreaId equals other.Id
                                      where other.Id != area.Id && other.ManagerId == manager && other.IsActive
                                      select new
                                      {
                                          coverage.GeneratorId,
                                          other.Latitude,
                                          other.Longitude,
                                          other.RadiusMeters
                                      }).ToListAsync(ct);
            foreach (var resident in residents)
            {
                var covered = Geography.ValidPoint(resident.Latitude, resident.Longitude) &&
                    (model.IsActive && Geography.Contains(model.Latitude, model.Longitude, model.RadiusMeters, resident.Latitude, resident.Longitude)
                    || alternatives.Any(other => other.GeneratorId == resident.GeneratorId && Geography.Contains(other.Latitude, other.Longitude, other.RadiusMeters, resident.Latitude, resident.Longitude)));
                if (!covered)
                    throw new BusinessRuleException("This change would leave an active subscriber outside generator coverage. Keep their location covered before saving.");
            }
        }
        area.ManagerId = manager;
        area.Name = name;
        area.IsActive = model.IsActive;
        area.Latitude = Geography.Normalize(model.Latitude!.Value);
        area.Longitude = Geography.Normalize(model.Longitude!.Value);
        area.RadiusMeters = model.RadiusMeters;
        area.Version++;
        if (model.Id is null)
            db.Areas.Add(area);
        db.AuditLogs.Add(new()
        {
            Actor = actor,
            Action = "AreaSaved",
            EntityId = area.Id,
            Detail = area.Name,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await catalogue.PublishCatalogueAsync(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}

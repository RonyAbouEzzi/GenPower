using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Services;

public sealed class OwnershipRules(AdminDbContext db)
{
    public async Task<string?> ResolveManagerAsync(string? selected, CancellationToken ct)
    {
        if (!db.HasGlobalAccess)
        {
            if (db.CurrentManagerId is null || (!string.IsNullOrEmpty(selected) && selected != db.CurrentManagerId))
                throw new BusinessRuleException("Choose your own manager account.");
            return db.CurrentManagerId;
        }
        if (selected is null && db.IsSystemContext)
            return null; // Legacy isolated integration fixtures only.
        if (string.IsNullOrWhiteSpace(selected) || !await db.Users.AnyAsync(u => u.Id == selected && db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == "Manager")), ct))
            throw new BusinessRuleException("Choose a valid generator owner (Manager).");
        return selected;
    }
    public async Task CheckAssignmentAsync(Generator generator, Plan plan, Customer customer, CancellationToken ct)
    {
        if (generator.ManagerId != plan.ManagerId)
            throw new BusinessRuleException("The selected plan belongs to a different generator owner.");
        if (plan.GeneratorId != generator.Id)
            throw new BusinessRuleException("The selected plan is not assigned to this generator.");
        if (generator.ManagerId is null && db.IsSystemContext)
            return;

        if (!GenPower.Contracts.Geography.ValidPoint(customer.Latitude, customer.Longitude))
            throw new BusinessRuleException("The resident must choose their service location on the map before applying.");
        var coverage = await (from link in db.GeneratorCoverages
                              join area in db.Areas on link.AreaId equals area.Id
                              where link.GeneratorId == generator.Id && area.ManagerId == generator.ManagerId && area.IsActive
                              select area).ToListAsync(ct);
        if (!coverage.Any(area => GenPower.Contracts.Geography.Contains(area.Latitude, area.Longitude, area.RadiusMeters, customer.Latitude, customer.Longitude)))
            throw new BusinessRuleException("This generator does not cover the resident's selected map location.");
    }
}

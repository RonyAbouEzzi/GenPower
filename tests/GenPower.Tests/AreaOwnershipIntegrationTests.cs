using System.Security.Claims;
using GenPower.Admin.Data;
using GenPower.Admin.Messaging;
using GenPower.Admin.Models;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Repositories;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Tests;

[Collection("Monthly billing database")]
public sealed class AreaOwnershipIntegrationTests
{
    [RequiresReadingDatabases]
    public async Task Managers_control_their_areas_and_Admin_must_assign_a_valid_owner()
    {
        var options = new DbContextOptionsBuilder<AdminDbContext>()
            .UseMySQL(Environment.GetEnvironmentVariable("GENPOWER_TEST_ADMIN_DB")!).Options;
        var a = Guid.NewGuid().ToString();
        var b = Guid.NewGuid().ToString();
        var areaB = Guid.NewGuid().ToString();
        var actor = "area-test-" + a;
        await using var system = new AdminDbContext(options);
        var role = await system.Roles.SingleOrDefaultAsync(r => r.Name == "Manager");
        var newRole = role is null;
        role ??= new GenPower.Admin.Models.ManagementRole("Manager") { Id = Guid.NewGuid().ToString(), NormalizedName = "MANAGER" };
        if (newRole)
            system.Roles.Add(role);
        ManagerScope Scope(string? owner, bool admin = false) => new(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(admin
                    ? [new Claim(ClaimTypes.Role, "Admin")]
                    : [new Claim(ClaimTypes.Role, "Manager"), new Claim(ManagerScope.Claim, owner!)], "Test"))
            }
        });
        AreaService Service(AdminDbContext db) => new(db, new CatalogueService(db, new AdminRepository(db), new OutboxWriter(db)));
        string? areaA = null;
        string? adminArea = null;
        try
        {
            foreach (var id in new[] { a, b })
            {
                system.Users.Add(new ApplicationUser { Id = id, UserName = id, Email = id + "@example.test" });
                system.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = role.Id });
            }
            system.Areas.Add(new()
            {
                Id = areaB,
                ManagerId = b,
                Name = "Area B " + b,
                IsActive = true,
                Version = 1
            });
            await system.SaveChangesAsync();
            await using (var owner = new AdminDbContext(options, Scope(a)))
            {
                var service = Service(owner);
                await service.SaveAsync(new AreaForm { Name = "Area A " + a, Latitude = 33.8938, Longitude = 35.5018, RadiusMeters = 500 }, actor, default);
                var own = Assert.Single(await service.ListAsync(default));
                areaA = own.Id;
                Assert.Equal(a, own.ManagerId);
                await service.SaveAsync(new()
                {
                    Latitude = own.Latitude,
                    Longitude = own.Longitude,
                    RadiusMeters = own.RadiusMeters,
                    Id = own.Id,
                    Name = own.Name + " edited",
                    Version = own.Version
                }, actor, default);
                Assert.EndsWith("edited", (await service.FindAsync(own.Id, default))!.Name);
                await Assert.ThrowsAsync<BusinessRuleException>(() => service.SaveAsync(new() { Name = "Forged area", ManagerId = b }, actor, default));
                await Assert.ThrowsAsync<BusinessRuleException>(() => service.SaveAsync(new() { Id = areaB, Name = "Foreign edit", Version = 1 }, actor, default));
                Assert.Null(await service.FindAsync(areaB, default));
                var snapshot = await owner.OutboxMessages.Where(m => m.MessageType == "PlanCatalogueUpdated").OrderByDescending(m => m.CreatedAt).FirstAsync();
                Assert.Contains(areaB, snapshot.Payload); // The public catalogue still contains every owner's areas.
            }
            await using (var admin = new AdminDbContext(options, Scope(null, admin: true)))
            {
                var service = Service(admin);
                await Assert.ThrowsAsync<BusinessRuleException>(() => service.SaveAsync(new() { Name = "Missing owner" }, actor, default));
                await Assert.ThrowsAsync<BusinessRuleException>(() => service.SaveAsync(new() { Name = "Invalid owner", ManagerId = Guid.NewGuid().ToString() }, actor, default));
                await service.SaveAsync(new()
                {
                    Latitude = 33.9,
                    Longitude = 35.51,
                    RadiusMeters = 500,
                    Name = "Admin area " + a,
                    ManagerId = b
                }, actor, default);
                var assigned = (await service.ListAsync(default)).Single(x => x.Name == "Admin area " + a);
                adminArea = assigned.Id;
                Assert.Equal(b, assigned.ManagerId);
                system.Generators.Add(new()
                {
                    Id = a,
                    ManagerId = a,
                    Name = "Area test generator",
                    Location = "Beirut",
                    CapacityAmps = 10,
                    IsActive = true,
                    Version = 1
                });
                system.GeneratorCoverages.Add(new()
                {
                    GeneratorId = a,
                    AreaId = areaA!
                });
                await system.SaveChangesAsync();
                var old = await service.FindAsync(areaA!, default);
                await Assert.ThrowsAsync<BusinessRuleException>(() => service.SaveAsync(new() { Id = old!.Id, Name = old.Name, ManagerId = b, Version = old.Version }, actor, default));
                await Assert.ThrowsAsync<BusinessRuleException>(() => new CatalogueService(admin, new AdminRepository(admin), new OutboxWriter(admin))
                    .SaveGeneratorAsync(new()
                    {
                        Name = "Wrong coverage",
                        ManagerId = a,
                        AreaIds = [areaB],
                        Location = "Beirut",
                        CapacityAmps = 10,
                        IsActive = true
                    }, actor, default));
            }
        }
        finally
        {
            await system.OutboxMessages.Where(m => m.Payload.Contains(a) || m.Payload.Contains(b)).ExecuteDeleteAsync();
            await system.AuditLogs.Where(x => x.Actor == actor).ExecuteDeleteAsync();
            await system.GeneratorCoverages.Where(c => c.GeneratorId == a).ExecuteDeleteAsync();
            await system.Generators.Where(g => g.Id == a).ExecuteDeleteAsync();
            await system.Areas.Where(x => x.Id == areaB || x.Id == areaA || x.Id == adminArea).ExecuteDeleteAsync();
            await system.UserRoles.Where(x => x.UserId == a || x.UserId == b).ExecuteDeleteAsync();
            await system.Users.Where(x => x.Id == a || x.Id == b).ExecuteDeleteAsync();
            if (newRole)
                await system.Roles.Where(x => x.Id == role.Id).ExecuteDeleteAsync();
        }
    }
}

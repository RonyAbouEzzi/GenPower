using GenPower.Admin.Models;
using GenPower.Admin.Models.Entities;
using GenPower.Admin.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Data;

public static class AdminBootstrap
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config, IHostEnvironment environment)
    {
        await using var scope = services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<ManagementRole>>();
        foreach (var role in new[] { "Admin", "Manager", "Staff", "Collector" })
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new ManagementRole(role));
        var db = scope.ServiceProvider.GetRequiredService<AdminDbContext>();
        if (!await db.CatalogueStates.AnyAsync())
        {
            db.CatalogueStates.Add(new CatalogueState { Id = 1, Version = 0 });
            await db.SaveChangesAsync();
        }
        var accounts=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var bootstrapEmail=config["Bootstrap:ManagementAdminEmail"];var bootstrapPassword=config["Bootstrap:ManagementAdminPassword"];
        if((await accounts.GetUsersInRoleAsync("Admin")).Count==0&&!string.IsNullOrWhiteSpace(bootstrapEmail)&&!string.IsNullOrWhiteSpace(bootstrapPassword))
        {
            if(await accounts.FindByEmailAsync(bootstrapEmail) is not null)throw new InvalidOperationException("The management bootstrap email already belongs to another account.");
            var first=new ApplicationUser{Email=bootstrapEmail,UserName=bootstrapEmail,EmailConfirmed=true,DisplayName="GenPower administrator"};
            var created=await accounts.CreateAsync(first,bootstrapPassword);if(!created.Succeeded)throw new InvalidOperationException("Management administrator setup failed: "+string.Join("; ",created.Errors.Select(e=>e.Description)));
            var assigned=await accounts.AddToRoleAsync(first,"Admin");if(!assigned.Succeeded)throw new InvalidOperationException("Management administrator role assignment failed.");
        }
        if (!environment.IsDevelopment() || !config.GetValue<bool>("Demo:Enabled"))
            return;
        var password = config["Demo:Password"];
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Set Demo:Password before enabling demonstration data.");
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var role in new[] { "Admin", "Manager", "Staff", "Collector" })
        {
            var email = $"{role.ToLowerInvariant()}@genpower.test";
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = email, Email = email };
                var result = await users.CreateAsync(user, password);
                if (!result.Succeeded)
                    throw new InvalidOperationException(string.Join(" ", result.Errors.Select(x => x.Description)));
            }
            foreach (var assigned in role == "Admin" ? new[] { "Admin", "Manager", "Staff", "Collector" } : new[] { role })
                if (!await users.IsInRoleAsync(user, assigned))
                    await users.AddToRoleAsync(user, assigned);
        }

        var manager = await users.FindByEmailAsync("manager@genpower.test") ?? throw new InvalidOperationException("Demo manager missing.");
        if (manager.BusinessName is null)
        {
            manager.BusinessName = "Hamra Energy";
            if (manager.DisplayName is null or "Hamra Energy")
                manager.DisplayName = "Demo manager";
            await users.UpdateAsync(manager);
        }
        foreach (var role in new[] { "Staff", "Collector" })
        {
            var member = await users.FindByEmailAsync(role.ToLowerInvariant() + "@genpower.test");
            if (member is not null)
            {
                member.ManagerId = manager.Id;
                member.DisplayName = role + " demo";
                await users.UpdateAsync(member);
            }
        }
        if (!await db.Areas.AnyAsync())
        {
            db.Areas.Add(new()
            {
                Id = "demo-hamra",
                ManagerId = manager.Id,
                Latitude = 33.8938,
                Longitude = 35.5018,
                RadiusMeters = 1000,
                Name = "Hamra, Beirut",
                IsActive = true,
                Version = 1
            });
            await db.SaveChangesAsync();
        }
        if (!await db.Generators.AnyAsync())
        {
            db.Generators.Add(new Generator { Id = Guid.NewGuid().ToString(), ManagerId = manager.Id, Name = "Hamra station", Location = "Hamra, Beirut", CapacityAmps = 100, AllocatedAmps = 0, IsActive = true, Version = 1 });
            await db.SaveChangesAsync();
        }
        var generators = await db.Generators.Where(g => g.ManagerId == manager.Id).OrderBy(g => g.Name).ThenBy(g => g.Id).ToListAsync();
        foreach (var g in generators)
            if (!await db.GeneratorCoverages.AnyAsync(c => c.GeneratorId == g.Id))
                db.GeneratorCoverages.Add(new()
                {
                    GeneratorId = g.Id,
                    AreaId = "demo-hamra"
                });
        await db.SaveChangesAsync();
        if (generators.FirstOrDefault() is { } generator && !await db.Plans.AnyAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            foreach (var (name, type, amps, rate, fixedAmount) in new[] { ("Metered Essential", "Metered", 5, (decimal?)0.35, (decimal?)null), ("Metered Plus", "Metered", 10, (decimal?)0.35, (decimal?)null), ("Fixed Essential", "Fixed", 5, (decimal?)null, (decimal?)50), ("Fixed Plus", "Fixed", 10, (decimal?)null, (decimal?)90) })
                db.Plans.Add(new Plan { Id = Guid.NewGuid().ToString(), ManagerId = manager.Id, GeneratorId = generator.Id, Name = name, BillingType = type, Amps = amps, PricePerKwh = rate, FixedMonthlyAmount = fixedAmount, IsActive = true });
            await db.SaveChangesAsync();
            await scope.ServiceProvider.GetRequiredService<CatalogueService>().PublishCatalogueAsync(default);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
    }
}

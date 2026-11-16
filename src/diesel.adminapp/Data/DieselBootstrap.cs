using DieselManagement.Domain;
using DieselManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace DieselManagement.Infrastructure.Data;
public static class DieselBootstrap
{
    public static async Task InitializeAsync(IServiceProvider services,IConfiguration config)
    {
        using var scope=services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<DieselDbContext>();
        if(config.GetValue<bool>("Database:Initialize"))await db.Database.MigrateAsync();
        var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();foreach(var role in Roles.All)if(!await roles.RoleExistsAsync(role)){var result=await roles.CreateAsync(new IdentityRole(role));if(!result.Succeeded)throw new InvalidOperationException("Could not initialize supplier roles.");}
        var users=scope.ServiceProvider.GetRequiredService<UserManager<DieselUser>>();var email=config["Bootstrap:AdminEmail"];var password=config["Bootstrap:AdminPassword"];
        if((await users.GetUsersInRoleAsync(Roles.Admin)).Count==0&&!string.IsNullOrWhiteSpace(email)&&!string.IsNullOrWhiteSpace(password)){
            if(await users.FindByEmailAsync(email) is not null)throw new InvalidOperationException("Bootstrap email already belongs to a non-admin account.");
            var u=new DieselUser{UserName=email,Email=email,EmailConfirmed=true,DisplayName="Supplier administrator"};var result=await users.CreateAsync(u,password);if(!result.Succeeded)throw new InvalidOperationException("Supplier administrator setup failed: "+string.Join("; ",result.Errors.Select(e=>e.Description)));await users.AddToRoleAsync(u,Roles.Admin);}
    }
}

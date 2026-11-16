using GenPower.Client.Models;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Data;

public static class ClientBootstrap
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config, IHostEnvironment environment)
    {
        await using var scope = services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<ResidentRole>>();
        if (!await roles.RoleExistsAsync("Customer"))
            await roles.CreateAsync(new ResidentRole("Customer"));
        if (!environment.IsDevelopment() || !config.GetValue<bool>("Demo:Enabled"))
            return;
        var password = config["Demo:Password"];
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Set Demo:Password to enable demonstration accounts.");
        var db = scope.ServiceProvider.GetRequiredService<ClientDbContext>();
        if (!await db.AreaCopies.AnyAsync(a => a.Id == "demo-hamra"))
        {
            db.AreaCopies.Add(new()
            {
                Id = "demo-hamra",
                Name = "Hamra, Beirut",
                IsActive = true
            });
            await db.SaveChangesAsync();
        }
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var service = scope.ServiceProvider.GetRequiredService<ResidentService>();
        foreach (var (email, name) in new[] { ("resident@genpower.test", "Rami Haddad"), ("fixed@genpower.test", "Maya Khoury") })
            if (await users.FindByEmailAsync(email) is null)
                await service.RegisterAsync(new RegisterViewModel { Latitude = 33.8938, Longitude = 35.5018, Email = email, FullName = name, Phone = "+96170123456", Address = "Beirut, Lebanon", Password = password, ConfirmPassword = password });
    }
}

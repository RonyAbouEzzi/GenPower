using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using GenPower.Admin.Models;
namespace GenPower.Admin.Security;

public sealed class ManagerScope(IHttpContextAccessor accessor)
{
    public const string Claim = "genpower_manager";
    public bool IsSystem => accessor.HttpContext is null;
    public bool IsAdmin => accessor.HttpContext?.User.IsInRole("Admin") == true;
    public bool IsGlobal => IsSystem || IsAdmin;
    public bool IsCollector => accessor.HttpContext?.User is { } user && user.IsInRole("Collector")
        && !IsAdmin && !user.IsInRole("Manager") && !user.IsInRole("Staff");
    public string? CollectorId => IsCollector ? accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) : null;
    public string? ManagerId => accessor.HttpContext?.User.FindFirstValue(Claim);
    private readonly HashSet<string> transfers = [];
    public void AllowSubscriptionTransfer(string id) => transfers.Add(id);
    public bool IsAllowedTransfer(object entity) => entity is GenPower.Admin.Models.Entities.Subscription s && transfers.Contains(s.Id);
}
public sealed class ManagerClaimsFactory(UserManager<ApplicationUser> users, RoleManager<ManagementRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, ManagementRole>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        var manager = identity.HasClaim(identity.RoleClaimType, "Manager") ? user.Id : user.ManagerId;
        if (!string.IsNullOrWhiteSpace(manager))
            identity.AddClaim(new Claim(ManagerScope.Claim, manager));
        return identity;
    }
}

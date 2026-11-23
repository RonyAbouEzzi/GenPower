using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
namespace DieselManagement.Web.Infrastructure.Authentication;
public sealed class SupplierCookieEvents(DieselDbContext db):CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext c){var id=c.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);var u=id is null?null:await db.Users.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==id);var role=c.Principal?.FindFirstValue(ClaimTypes.Role);var actual=u is null?null:await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==id select r.Name).SingleOrDefaultAsync();var stamp=c.Principal?.FindFirstValue("AspNet.Identity.SecurityStamp");if(u is null||!u.IsActive||role!=actual||stamp!=u.SecurityStamp){c.RejectPrincipal();await c.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);}}
}

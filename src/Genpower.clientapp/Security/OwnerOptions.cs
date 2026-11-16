using GenPower.Admin.Data;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Security;

public static class OwnerOptions
{
    public static async Task<List<SelectListItem>> ManagersAsync(AdminDbContext db, CancellationToken ct) =>
        await (from u in db.Users
               join ur in db.UserRoles on u.Id equals ur.UserId
               join r in db.Roles on ur.RoleId equals r.Id
               where r.Name == "Manager"
               select new SelectListItem(u.DisplayName ?? u.Email, u.Id)).ToListAsync(ct);
}

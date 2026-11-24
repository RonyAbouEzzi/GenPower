using GenPower.Admin.Data;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Security;

public static class OwnerOptions
{
    public static async Task<List<SelectListItem>> ManagersAsync(AdminDbContext db, CancellationToken ct)
    {
        var owners = await (from u in db.Users.AsNoTracking()
                            join ur in db.UserRoles on u.Id equals ur.UserId
                            join r in db.Roles on ur.RoleId equals r.Id
                            where r.Name == "Manager"
                            orderby u.BusinessName ?? u.DisplayName ?? u.Email, u.DisplayName, u.Id
                            select new { u.Id, u.BusinessName, u.DisplayName, u.Email }).ToListAsync(ct);
        return owners.Select(owner =>
        {
            var name = owner.DisplayName ?? owner.Email ?? "Generator owner";
            return new SelectListItem(owner.BusinessName is { } business ? $"{business} · {name}" : name, owner.Id);
        }).ToList();
    }
}

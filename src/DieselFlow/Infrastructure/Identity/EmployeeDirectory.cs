using DieselManagement.Application.Abstractions;
using DieselManagement.Domain;
using DieselManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
namespace DieselManagement.Infrastructure.Identity;
public sealed class EmployeeDirectory(DieselDbContext db):IEmployeeDirectory
{
    public Task<bool> ActiveDriverAsync(string id,CancellationToken ct=default)=>
        (from user in db.Users join userRole in db.UserRoles on user.Id equals userRole.UserId join role in db.Roles on userRole.RoleId equals role.Id
         where user.Id==id && user.IsActive && role.Name==Roles.Driver select user.Id).AnyAsync(ct);
}

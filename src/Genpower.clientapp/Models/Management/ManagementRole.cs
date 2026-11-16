using Microsoft.AspNetCore.Identity;
namespace GenPower.Admin.Models;
public sealed class ManagementRole : IdentityRole
{
    public ManagementRole() { }
    public ManagementRole(string name) : base(name) { }
}

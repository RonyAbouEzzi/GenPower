using Microsoft.AspNetCore.Identity;
namespace GenPower.Client.Models;
public sealed class ResidentRole : IdentityRole
{
    public ResidentRole() { }
    public ResidentRole(string name) : base(name) { }
}

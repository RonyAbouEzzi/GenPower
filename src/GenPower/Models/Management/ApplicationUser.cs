using Microsoft.AspNetCore.Identity;
namespace GenPower.Admin.Models;

public sealed class ApplicationUser : IdentityUser
{
    public string? ManagerId
    {
        get; set;
    }
    public string? DisplayName
    {
        get; set;
    }
    public string? BusinessName { get; set; }

}

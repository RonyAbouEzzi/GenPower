using Microsoft.AspNetCore.Identity;
namespace DieselManagement.Infrastructure.Identity;
public sealed class DieselUser : IdentityUser
{
    public string DisplayName {get;set;}="";
    public string? WarehouseId {get;set;}
    public bool IsActive {get;set;}=true;
}

using DieselManagement.Domain;
using DieselManagement.Domain.Entities;
namespace DieselManagement.Application.Services;
public static class Access
{
    public static void Customer(Actor a,string customerId){if(!a.IsOperator && (a.Role!=Roles.Customer || a.CustomerId!=customerId))throw new RuleException("This customer record is not available to your account.");}
    public static void Warehouse(Actor a,string warehouseId){if(!a.IsOperator && (a.Role!=Roles.Warehouse || a.WarehouseId!=warehouseId))throw new RuleException("This warehouse is not assigned to you.");}
    public static void Delivery(Actor a,Delivery d){if(a.Role==Roles.Driver && d.DriverId==a.Id)return;Warehouse(a,d.WarehouseId);}
    public static string Text(string? value,string label,int max=100){var s=value?.Trim()??"";if(s.Length==0||s.Length>max)throw new RuleException($"{label} is required and must be no longer than {max} characters.");return s;}
    public static void Coordinates(double? lat,double? lng){if(lat.HasValue!=lng.HasValue || lat is < -90 or >90 || lng is < -180 or >180 || (lat.HasValue&&!double.IsFinite(lat.Value)) || (lng.HasValue&&!double.IsFinite(lng.Value)))throw new RuleException("Enter a valid latitude and longitude together.");}
    public static void Version(Entity e,long version){if(e.Version!=version)throw new RuleException("This record changed while you were viewing it. Refresh the page and try again.");}
}

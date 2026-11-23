namespace DieselManagement.Domain.Entities;
public sealed class DeliveryTruck : Entity
{
public string PlateNumber {get;set;}=""; public decimal CapacityLitres {get;set;} public decimal CurrentLoadLitres {get;set;}
public string? DefaultDriverId {get;set;} public bool IsActive {get;set;}=true;
}

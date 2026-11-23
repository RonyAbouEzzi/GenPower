namespace DieselManagement.Domain.Entities;
public sealed class DieselTank : Entity
{
public string WarehouseId {get;set;}=""; public string Name {get;set;}=""; public decimal CapacityLitres {get;set;}
public decimal CurrentLitres {get;set;} public decimal ReservedLitres {get;set;} public decimal MinimumLitres {get;set;}
public decimal AverageCostPerLitre {get;set;} public bool IsActive {get;set;}=true; public decimal AvailableLitres=>CurrentLitres-ReservedLitres;
}

namespace DieselManagement.Domain.Entities;
public sealed class InventoryMovement : Entity
{
public string TankId {get;set;}=""; public string WarehouseId {get;set;}=""; public string? OrderId {get;set;} public string? DeliveryId {get;set;}
public string Type {get;set;}=""; public decimal QuantityLitres {get;set;} public decimal BalanceAfter {get;set;}
public decimal? UnitCost {get;set;} public string Reason {get;set;}=""; public string EmployeeId {get;set;}="";
}

namespace DieselManagement.Domain.Entities;
public sealed class Delivery : Entity
{
public string OrderId {get;set;}=""; public string TruckId {get;set;}=""; public string DriverId {get;set;}=""; public string WarehouseId {get;set;}="";
public string TankId {get;set;}=""; public DateTime ScheduledAt {get;set;} public DateTime ScheduledUntil {get;set;}
public decimal PlannedLitres {get;set;} public decimal LoadedLitres {get;set;} public decimal DeliveredLitres {get;set;}
public decimal ReturnedLitres {get;set;} public decimal UnitCostSnapshot {get;set;} public string Status {get;set;}="Assigned";
public bool IsPrepared {get;set;} public DateTime? CompletedAt {get;set;} public string Notes {get;set;}="";
public decimal AwaitingReturnLitres=>Math.Max(0,LoadedLitres-DeliveredLitres-ReturnedLitres);
}

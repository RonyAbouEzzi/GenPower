namespace DieselManagement.Domain.Entities;
public sealed class StockReservation : Entity
{
public string OrderId {get;set;}=""; public string TankId {get;set;}=""; public decimal RemainingLitres {get;set;}
}

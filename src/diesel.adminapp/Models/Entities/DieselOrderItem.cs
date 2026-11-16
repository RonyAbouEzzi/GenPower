namespace DieselManagement.Domain.Entities;
public sealed class DieselOrderItem : Entity
{
public string OrderId {get;set;}=""; public string Description {get;set;}="Diesel"; public decimal QuantityLitres {get;set;}
public decimal PricePerLitre {get;set;} public decimal Amount {get;set;}
}

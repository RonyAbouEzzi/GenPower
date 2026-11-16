namespace DieselManagement.Domain.Entities;
public sealed class Invoice : Entity
{
public string Number {get;set;}=""; public string OrderId {get;set;}=""; public string DeliveryId {get;set;}=""; public string CustomerId {get;set;}="";
public string CustomerName {get;set;}=""; public string DeliveryAddress {get;set;}=""; public decimal QuantityLitres {get;set;}
public decimal PricePerLitre {get;set;} public decimal DeliveryFee {get;set;} public decimal Total {get;set;} public decimal PaidAmount {get;set;}
public decimal CreditedAmount {get;set;} public decimal UsdToLbp {get;set;} public string Status {get;set;}="Unpaid"; public DateTime DueAt {get;set;}
public decimal BalanceDue=>Math.Max(0,Total-CreditedAmount-PaidAmount);
}

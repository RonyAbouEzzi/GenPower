namespace DieselManagement.Domain.Entities;
public sealed class CustomerAddress : Entity
{
public string CustomerId {get;set;}=""; public string Label {get;set;}=""; public string Address {get;set;}="";
public double? Latitude {get;set;} public double? Longitude {get;set;} public bool IsActive {get;set;}=true;
}

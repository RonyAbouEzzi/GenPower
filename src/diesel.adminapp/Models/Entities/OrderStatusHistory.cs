namespace DieselManagement.Domain.Entities;
public sealed class OrderStatusHistory : Entity
{
public string OrderId {get;set;}=""; public string Status {get;set;}=""; public string EmployeeId {get;set;}=""; public string Note {get;set;}="";
}

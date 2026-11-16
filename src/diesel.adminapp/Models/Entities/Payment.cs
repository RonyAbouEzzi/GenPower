namespace DieselManagement.Domain.Entities;
public sealed class Payment : Entity
{
public string InvoiceId {get;set;}=""; public string OrderId {get;set;}=""; public string CustomerId {get;set;}="";
public string AttemptId {get;set;}=""; public decimal Amount {get;set;} public string Method {get;set;}="Simulation";
public string Outcome {get;set;}="Pending"; public string Kind {get;set;}="Payment"; public string? OriginalPaymentId {get;set;}
public string EmployeeId {get;set;}=""; public string Note {get;set;}="";
}

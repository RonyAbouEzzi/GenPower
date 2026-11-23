namespace DieselManagement.Domain.Entities;
public sealed class MessageLog : Entity
{
public string? MessageId {get;set;} public string MessageType {get;set;}=""; public string Direction {get;set;}="";
public string Status {get;set;}=""; public string? Detail {get;set;}
}

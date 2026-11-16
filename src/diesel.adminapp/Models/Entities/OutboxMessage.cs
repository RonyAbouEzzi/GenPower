namespace DieselManagement.Domain.Entities;
public sealed class OutboxMessage : Entity
{
public string MessageType {get;set;}=""; public string RoutingKey {get;set;}=""; public string Payload {get;set;}="";
public DateTime? PublishedAt {get;set;} public int Attempts {get;set;} public string? LastError {get;set;}
}

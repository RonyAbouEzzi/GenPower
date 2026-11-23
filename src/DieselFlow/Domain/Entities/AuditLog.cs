namespace DieselManagement.Domain.Entities;
public sealed class AuditLog : Entity
{
public string ActorId {get;set;}=""; public string Action {get;set;}=""; public string EntityId {get;set;}=""; public string Detail {get;set;}="";
}

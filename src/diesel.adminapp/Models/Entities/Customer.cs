namespace DieselManagement.Domain.Entities;
public sealed class Customer : Entity
{
public string? UserId {get;set;} public string Source {get;set;}="Direct"; public string? ExternalOwnerId {get;set;}
public string Name {get;set;}=""; public string Email {get;set;}=""; public string Phone {get;set;}=""; public bool IsActive {get;set;}=true;
}

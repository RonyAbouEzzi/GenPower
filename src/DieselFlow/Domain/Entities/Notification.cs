namespace DieselManagement.Domain.Entities;
public sealed class Notification : Entity
{
public string? UserId {get;set;} public string? CustomerId {get;set;} public string? Role {get;set;} public string? WarehouseId {get;set;}
public string Title {get;set;}=""; public string Body {get;set;}=""; public string? OrderId {get;set;} public bool IsRead {get;set;} public DateTime? RealtimeSentAt {get;set;}
}

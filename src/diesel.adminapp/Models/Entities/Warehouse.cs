namespace DieselManagement.Domain.Entities;
public sealed class Warehouse : Entity
{
public string Name {get;set;}=""; public string Address {get;set;}=""; public bool IsActive {get;set;}=true;
}

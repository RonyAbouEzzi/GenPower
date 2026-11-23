namespace DieselManagement.Domain.Entities;
public abstract class Entity
{
    public string Id {get;set;}=Guid.NewGuid().ToString();
    public DateTime CreatedAt {get;set;}=DateTime.UtcNow;
    public long Version {get;set;}=1;
}

namespace GenPower.Client.Models.Entities;

public partial class GeneratorCopy
{
    public string Id { get; set; } = null!; public string Name { get; set; } = null!; public string Location { get; set; } = null!;
    public string? ManagerId
    {
        get; set;
    }
    public string ManagerName { get; set; } = null!; public int CapacityAmps
    {
        get; set;
    }
    public int AvailableAmps
    {
        get; set;
    }
    public bool IsActive
    {
        get; set;
    }
}

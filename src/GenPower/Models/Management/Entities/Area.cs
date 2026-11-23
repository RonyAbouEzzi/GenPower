namespace GenPower.Admin.Models.Entities;

public partial class Area
{
    public double? Latitude
    {
        get; set;
    }
    public double? Longitude
    {
        get; set;
    }
    public int? RadiusMeters
    {
        get; set;
    }

    public string Id { get; set; } = null!;
    public string? ManagerId
    {
        get; set;
    }
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}

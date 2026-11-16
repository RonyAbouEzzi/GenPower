namespace GenPower.Client.Models.Entities;

public partial class AreaCopy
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

    public string Id { get; set; } = null!; public string Name { get; set; } = null!; public bool IsActive
    {
        get; set;
    }
}

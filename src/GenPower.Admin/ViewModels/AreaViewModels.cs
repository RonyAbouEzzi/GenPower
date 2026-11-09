using System.ComponentModel.DataAnnotations;
namespace GenPower.Admin.ViewModels;

public sealed class AreaForm
{
    [Required, Range(-90d, 90d)]
    public double? Latitude
    {
        get; set;
    }
    [Required, Range(-180d, 180d)]
    public double? Longitude
    {
        get; set;
    }
    [Required, Range(1, 100000)] public int? RadiusMeters { get; set; } = 500;
    public string? Id
    {
        get; set;
    }
    public string? ManagerId
    {
        get; set;
    }
    [StringLength(100)] public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public long Version
    {
        get; set;
    }
}

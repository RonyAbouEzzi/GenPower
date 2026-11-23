namespace GenPower.Admin.ViewModels;

public sealed class LocationPickerViewModel
{
    public double? Latitude
    {
        get; set;
    }
    public double? Longitude
    {
        get; set;
    }
    public int? RadiusMeters { get; set; } = 500;
    public string? Heading { get; set; }
    public string? Hint { get; set; }
    public bool Optional { get; set; }
    public bool Coverage
    {
        get; set;
    }
    public bool Locked
    {
        get; set;
    }
}

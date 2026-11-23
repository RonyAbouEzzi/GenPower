namespace GenPower.Client.ViewModels;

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
    public bool Coverage
    {
        get; set;
    }
    public bool Locked
    {
        get; set;
    }
}

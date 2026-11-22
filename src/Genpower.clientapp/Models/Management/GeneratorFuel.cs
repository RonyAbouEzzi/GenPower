namespace GenPower.Admin.Models.Entities;

public partial class Generator
{
    public double? FuelLatitude { get; set; }
    public double? FuelLongitude { get; set; }
    public decimal? TankLitres { get; set; }
    public decimal? FuelLitres { get; set; }
    public decimal? BurnLitresPerHour { get; set; }
    public decimal? RefillLitres => TankLitres - FuelLitres;
    public decimal? RunHours => BurnLitresPerHour > 0 ? FuelLitres / BurnLitresPerHour : null;
}

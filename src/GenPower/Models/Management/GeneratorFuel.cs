namespace GenPower.Admin.Models.Entities;

public partial class Generator
{
    public double? FuelLatitude { get; set; }
    public double? FuelLongitude { get; set; }
    public decimal? TankLitres { get; set; }
    public decimal? FuelLitres { get; set; }
    public decimal? BurnLitresPerHour { get; set; }
    public decimal? RuntimeFuelLitres { get; set; }
    public DateTime? FuelTrackingSinceUtc { get; set; }
    public decimal? RefillLitresAt(DateTime utcNow) =>
        TankLitres is decimal capacity && EstimatedFuelAt(utcNow) is decimal fuel
            ? decimal.Round(Math.Max(0, capacity - fuel), 3, MidpointRounding.ToZero)
            : null;

    public decimal? EstimatedFuelAt(DateTime utcNow)
    {
        var litres = RuntimeFuelLitres ?? FuelLitres;
        if (litres is not decimal fuel || FuelTrackingSinceUtc is not DateTime start || BurnLitresPerHour is not > 0)
            return litres;

        var elapsedHours = Math.Max(0, (utcNow - start).Ticks) / (decimal)TimeSpan.TicksPerHour;
        return Math.Max(0, fuel - elapsedHours * BurnLitresPerHour.Value);
    }

    public decimal? EstimatedRunHoursAt(DateTime utcNow) =>
        BurnLitresPerHour > 0 ? EstimatedFuelAt(utcNow) / BurnLitresPerHour : null;
}

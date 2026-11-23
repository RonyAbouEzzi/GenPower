using GenPower.Admin.Models.Entities;

namespace GenPower.Tests;

public sealed class GeneratorFuelTests
{
    private static readonly DateTime StartedAt = new(2026, 11, 23, 8, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Existing_generator_uses_recorded_fuel_until_tracking_starts()
    {
        var generator = new Generator { TankLitres = 300, FuelLitres = 270, BurnLitresPerHour = 22.5m };

        Assert.Equal(12m, generator.EstimatedRunHoursAt(StartedAt.AddDays(1)));
        Assert.Equal(30m, generator.RefillLitres);
    }

    [Fact]
    public void Running_estimate_counts_elapsed_time_and_stops_at_zero()
    {
        var generator = new Generator { FuelLitres = 270, BurnLitresPerHour = 22.5m, FuelTrackingSinceUtc = StartedAt };

        Assert.Equal(11.5m, generator.EstimatedRunHoursAt(StartedAt.AddMinutes(30)));
        Assert.Equal(0m, generator.EstimatedRunHoursAt(StartedAt.AddHours(13)));
    }

    [Fact]
    public void Paused_estimate_is_stable_and_resumes_from_the_saved_balance()
    {
        var generator = new Generator { FuelLitres = 270, BurnLitresPerHour = 22.5m, RuntimeFuelLitres = 225 };
        var resumedAt = StartedAt.AddHours(5);

        Assert.Equal(10m, generator.EstimatedRunHoursAt(resumedAt));

        generator.FuelTrackingSinceUtc = resumedAt;
        Assert.Equal(9m, generator.EstimatedRunHoursAt(resumedAt.AddHours(1)));
    }
}

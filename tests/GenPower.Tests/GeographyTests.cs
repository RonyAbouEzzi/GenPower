using GenPower.Contracts;
namespace GenPower.Tests;

public sealed class GeographyTests
{
    [Fact]
    public void CoverageLabelIsOptionalInMvcValidation()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.LoggingServiceCollectionExtensions.AddLogging(services);
        Microsoft.Extensions.DependencyInjection.MvcServiceCollectionExtensions.AddControllersWithViews(services);
        using var provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        var metadata = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.AspNetCore.Mvc.ModelBinding.IModelMetadataProvider>(provider);
        Assert.False(metadata.GetMetadataForProperties(typeof(GenPower.Admin.ViewModels.AreaForm)).Single(p=>p.PropertyName=="Name").IsRequired);
    }

    [Fact]
    public void Coverage_uses_distance_and_includes_its_boundary()
    {
        Assert.Equal(0, Geography.DistanceMeters(33.8938, 35.5018, 33.8938, 35.5018));
        Assert.InRange(Geography.DistanceMeters(0, 0, 1, 0), 111000, 111300);
        Assert.True(Geography.Contains(33.8938, 35.5018, 500, 33.894, 35.502));
        Assert.False(Geography.Contains(33.8938, 35.5018, 500, 33.92, 35.52));
        Assert.True(Geography.Contains(0, 0, 1000, 0, 1000 / 6371008.8 * 180 / Math.PI));
    }
    [Fact]
    public void Invalid_coordinates_and_unconfigured_legacy_coverage_fail_closed()
    {
        Assert.False(Geography.ValidPoint(double.NaN, 35));
        Assert.False(Geography.ValidPoint(34, double.PositiveInfinity));
        Assert.False(Geography.ValidPoint(91, 35));
        Assert.False(Geography.ValidPoint(34, 181));
        Assert.False(Geography.Contains(null, null, null, 33.9, 35.5));
        Assert.False(Geography.Contains(33.9, 35.5, 0, 33.9, 35.5));
    }
    [Fact]
    public void Distance_handles_the_date_line_and_precise_location_comparisons()
    {
        Assert.InRange(Geography.DistanceMeters(0, 179.999, 0, -179.999), 220, 224);
        Assert.True(Geography.SamePoint(33.8938, 35.5018, 33.893800001, 35.501800001));
        Assert.False(Geography.SamePoint(33.8938, 35.5018, 33.894, 35.5018));
        Assert.True(Geography.SamePoint(null, null, null, null));
    }
}

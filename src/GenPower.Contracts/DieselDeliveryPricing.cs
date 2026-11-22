namespace GenPower.Contracts;

public static class DieselDeliveryPricing
{
    public static decimal DistanceKilometres(double dispatchLatitude, double dispatchLongitude, double latitude, double longitude) =>
        decimal.Round((decimal)(Geography.DistanceMeters(dispatchLatitude, dispatchLongitude, latitude, longitude) / 1000), 3, MidpointRounding.AwayFromZero);

    public static decimal Fee(decimal baseFee, decimal perKilometre, decimal distance) =>
        decimal.Round(baseFee + perKilometre * distance, 2, MidpointRounding.AwayFromZero);
}

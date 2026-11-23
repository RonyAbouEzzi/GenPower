namespace GenPower.Contracts;

// Shared geographic arithmetic; application services own authorization and subscription rules.
public static class Geography
{
    public static bool ValidPoint(double? latitude, double? longitude) => latitude is double lat && longitude is double lng
        && double.IsFinite(lat) && double.IsFinite(lng) && lat >= -90 && lat <= 90 && lng >= -180 && lng <= 180;
    public static bool ValidCircle(double? latitude, double? longitude, int? radius) => ValidPoint(latitude, longitude) && radius is >= 1 and <= 100000;
    public static double Normalize(double value) => Math.Round(value, 7, MidpointRounding.AwayFromZero);
    public static bool SamePoint(double? latitude, double? longitude, double? otherLatitude, double? otherLongitude) =>
        latitude is null && longitude is null && otherLatitude is null && otherLongitude is null ||
        ValidPoint(latitude, longitude) && ValidPoint(otherLatitude, otherLongitude) && Normalize(latitude!.Value) == Normalize(otherLatitude!.Value) && Normalize(longitude!.Value) == Normalize(otherLongitude!.Value);
    public static double DistanceMeters(double latitude, double longitude, double otherLatitude, double otherLongitude)
    {
        if (!ValidPoint(latitude, longitude) || !ValidPoint(otherLatitude, otherLongitude))
            throw new ArgumentOutOfRangeException(nameof(latitude));
        const double radians = Math.PI / 180;
        var dLat = (otherLatitude - latitude) * radians;
        var dLng = (otherLongitude - longitude) * radians;
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(latitude * radians) * Math.Cos(otherLatitude * radians) * Math.Pow(Math.Sin(dLng / 2), 2);
        return 6371008.8 * 2 * Math.Atan2(Math.Sqrt(Math.Clamp(a, 0, 1)), Math.Sqrt(1 - Math.Clamp(a, 0, 1)));
    }
    public static bool Contains(double? centerLatitude, double? centerLongitude, int? radius, double? latitude, double? longitude) =>
        ValidCircle(centerLatitude, centerLongitude, radius) && ValidPoint(latitude, longitude) &&
        DistanceMeters(centerLatitude!.Value, centerLongitude!.Value, latitude!.Value, longitude!.Value) <= radius!.Value + 0.01;
}

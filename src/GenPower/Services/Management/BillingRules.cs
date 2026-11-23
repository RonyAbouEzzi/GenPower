using System.Globalization;
namespace GenPower.Admin.Services;

public static class BillingRules
{
    public static string CurrentPeriod => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Asia/Beirut").ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public static decimal Metered(decimal previous, decimal current, decimal pricePerKwh)
    {
        if (previous < 0 || current < previous || pricePerKwh <= 0)
            throw new BusinessRuleException("Meter readings or kWh price are invalid.");
        return decimal.Round((current - previous) * pricePerKwh, 2, MidpointRounding.AwayFromZero);
    }
    public static decimal Fixed(decimal monthlyAmount)
    {
        if (monthlyAmount <= 0)
            throw new BusinessRuleException("The fixed monthly amount must be positive.");
        return decimal.Round(monthlyAmount, 2, MidpointRounding.AwayFromZero);
    }
    public static decimal WithMaintenance(decimal baseAmount, decimal maintenance)
    {
        if (baseAmount < 0 || maintenance < 0 || maintenance > 1000000 || decimal.Round(maintenance, 2) != maintenance)
            throw new BusinessRuleException("Maintenance must be a non-negative amount with at most two decimal places.");
        var total = decimal.Round(baseAmount + maintenance, 2, MidpointRounding.AwayFromZero);
        if (total > 999999999999.99m)
            throw new BusinessRuleException("This invoice exceeds the supported amount. Check the reading and prices.");
        return total;
    }
    public static void CheckCapacity(int capacity, int allocated, int delta)
    {
        if (capacity <= 0 || allocated + delta < 0 || allocated + delta > capacity)
            throw new BusinessRuleException("Generator capacity is insufficient for this allocation.");
    }
    public static void ValidatePeriod(string period)
    {
        if (!DateTime.TryParseExact(period, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) || value.Year < 2020)
            throw new BusinessRuleException("Use a valid billing month (YYYY-MM).");
        var local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Asia/Beirut");
        if (value > new DateTime(local.Year, local.Month, 1))
            throw new BusinessRuleException("Future billing periods cannot be issued.");
    }
}

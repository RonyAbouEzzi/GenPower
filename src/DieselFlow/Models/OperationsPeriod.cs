namespace DieselManagement.Web.Models;

public sealed record OperationsPeriod(DateTime Today, int Days)
{
    private static readonly TimeZoneInfo Beirut = TimeZoneInfo.FindSystemTimeZoneById("Asia/Beirut");

    public DateTime StartUtc => ToUtc(Today.AddDays(1 - Days));
    public DateTime EndUtc => ToUtc(Today.AddDays(1));
    public DateTime TrendStartUtc => ToUtc(Today.AddDays(-6));
    public string Label => Days == 1 ? "Today" : $"Last {Days} days";

    public static OperationsPeriod Current(int days) => new(
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Beirut).Date,
        days is 7 or 30 ? days : 1);

    public static DateTime LocalDay(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Beirut).Date;

    private static DateTime ToUtc(DateTime date)
    {
        var midnight = DateTime.SpecifyKind(date, DateTimeKind.Unspecified);
        if (Beirut.IsInvalidTime(midnight)) midnight = midnight.AddHours(1);
        var offset = Beirut.IsAmbiguousTime(midnight)
            ? Beirut.GetAmbiguousTimeOffsets(midnight).Max()
            : Beirut.GetUtcOffset(midnight);
        return new DateTimeOffset(midnight, offset).UtcDateTime;
    }
}

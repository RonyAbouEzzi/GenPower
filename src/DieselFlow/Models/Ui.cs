using System.Globalization;

namespace DieselManagement.Web.Models;

public static class Ui
{
    public static string Q(decimal value) => value.ToString("#,##0.###");
    public static string Money(decimal value) => value.ToString("N2");
    public static string Rate(decimal value) => value.ToString("0.####");
    public static string InputNumber(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    public static string SourceLabel(string source) => source == "GenPower" ? "External" : source;

    public static string MapUrl(double latitude, double longitude) =>
        FormattableString.Invariant($"https://www.openstreetmap.org/?mlat={latitude}&mlon={longitude}#map=17/{latitude}/{longitude}");

    public static string Badge(string status) => status switch
    {
        "Approved" or "Delivered" or "Paid" or "Success" or "Active" => "good",
        "Cancelled" or "Rejected" or "Failed" or "Inactive" => "bad",
        "Pending" or "Assigned" or "Unpaid" or "Partially Paid" => "pending",
        _ => "neutral"
    };
}

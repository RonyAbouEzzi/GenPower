using System.Globalization;

namespace GenPower.Documents;

// Presentation data only. Monetary values come from the issued invoice snapshot.
public sealed record InvoiceDocument
{
    public required string Id { get; init; }
    public required string Period { get; init; }
    public required string CustomerName { get; init; }
    public string? Address { get; init; }
    public string? Phone { get; init; }
    public string? GeneratorName { get; init; }
    public string? GeneratorLocation { get; init; }
    public string? ManagerName { get; init; }
    public required string PlanName { get; init; }
    public required string BillingType { get; init; }
    public int Amps { get; init; }
    public string? MeterNumber { get; init; }
    public decimal? PreviousReading { get; init; }
    public decimal? CurrentReading { get; init; }
    public decimal? Consumption { get; init; }
    public decimal? UnitPrice { get; init; }
    public decimal? FixedAmount { get; init; }
    public decimal Maintenance { get; init; }
    public decimal Total { get; init; }
    public decimal PaidAmount { get; init; }
    public string? PaymentMethod { get; init; }
    public required string Currency { get; init; }
    public required string Status { get; init; }
    public DateTime IssuedAt { get; init; }
    public DateTime DueDate { get; init; }
    public bool IsMetered => BillingType == "Metered";
    public decimal EnergyAmount => Total - Maintenance;
    public decimal BalanceDue => Math.Max(0, Total - PaidAmount);
    public string Number => "GP-" + Safe(Period) + "-" + Safe(Id)[..Math.Min(12, Safe(Id).Length)];
    public string FileName => "GenPower-Invoice-" + Number + ".pdf";
    public string PeriodLabel => DateTime.TryParseExact(Period, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        ? date.ToString("MMMM yyyy", CultureInfo.InvariantCulture) : Period;
    public static string Money(decimal value) => value.ToString("N2", CultureInfo.InvariantCulture);
    public static string Reading(decimal? value) => value?.ToString("#,##0.###", CultureInfo.InvariantCulture) ?? "-";
    public static string Rate(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture) ?? "-";
    private static string Safe(string value) => new(value.Where(char.IsAsciiLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
}

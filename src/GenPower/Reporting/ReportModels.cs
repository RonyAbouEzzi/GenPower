namespace GenPower.Admin.Reporting;

public sealed record GeneratorReport(string Generator, decimal Billed, decimal Collected, decimal Outstanding, int AllocatedAmps, int CapacityAmps);
public sealed record ReportResult(string Period, string? GeneratorId, string Currency, IReadOnlyList<GeneratorReport> Rows)
{
    public decimal Billed => Rows.Sum(x => x.Billed); public decimal Collected => Rows.Sum(x => x.Collected); public decimal Outstanding => Rows.Sum(x => x.Outstanding);
}

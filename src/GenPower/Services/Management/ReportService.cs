using GenPower.Admin.Repositories;
using GenPower.Admin.Reporting;
namespace GenPower.Admin.Services;

public sealed class ReportService(IReportRepository repository, IConfiguration config)
{
    public async Task<ReportResult> GetAsync(string period, string? generatorId, CancellationToken ct)
    {
        BillingRules.ValidatePeriod(period);
        return new(period, string.IsNullOrWhiteSpace(generatorId) ? null : generatorId, config["Billing:Currency"] ?? "USD", await repository.ReadAsync(period, string.IsNullOrWhiteSpace(generatorId) ? null : generatorId, ct));
    }
}

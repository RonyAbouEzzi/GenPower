using GenPower.Admin.Data;
using GenPower.Admin.Reporting;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Repositories;

public interface IReportRepository
{
    Task<IReadOnlyList<GeneratorReport>> ReadAsync(string period, string? generatorId, CancellationToken ct);
}
public sealed class ReportRepository(AdminDbContext db) : IReportRepository
{
    public async Task<IReadOnlyList<GeneratorReport>> ReadAsync(string period, string? generatorId, CancellationToken ct)
    {
        var local = DateTime.ParseExact(period, "yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Beirut");
        var fromUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), zone);
        var to = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local.AddMonths(1), DateTimeKind.Unspecified), zone);
        var generators = await db.Generators.AsNoTracking().Where(x => generatorId == null || x.Id == generatorId).OrderBy(x => x.Name).ToListAsync(ct);
        var invoices = await (from i in db.Invoices.AsNoTracking() where i.Period == period select new { i.GeneratorId, i.Total, i.PaidAmount }).ToListAsync(ct);
        var payments = await (from p in db.PaymentLedgers.AsNoTracking() join i in db.Invoices on p.InvoiceId equals i.Id where p.Outcome == "Succeeded" && p.OccurredAt >= fromUtc && p.OccurredAt < to select new { i.GeneratorId, p.Amount }).ToListAsync(ct);
        return generators.Select(g => new GeneratorReport(g.Name, invoices.Where(x => x.GeneratorId == g.Id).Sum(x => x.Total), payments.Where(x => x.GeneratorId == g.Id).Sum(x => x.Amount), invoices.Where(x => x.GeneratorId == g.Id).Sum(x => x.Total - x.PaidAmount), g.AllocatedAmps, g.CapacityAmps)).ToArray();
    }
}

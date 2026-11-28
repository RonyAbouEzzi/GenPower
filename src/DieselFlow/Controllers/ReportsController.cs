using DieselManagement.Web.Reporting;
using GenPower.Documents;

namespace DieselManagement.Web.Controllers;

[Authorize(Roles = Roles.Operators)]
public sealed class ReportsController(DieselDbContext db, ReportReader reader, BusinessDocumentRenderer pdf)
    : BusinessController(db)
{
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, string? kind, string? customerId,
        string? status, string? format, CancellationToken ct, bool demo = false)
    {
        ReportPage report;
        try
        {
            report = await reader.ReadAsync(from, to, kind, string.IsNullOrWhiteSpace(customerId) ? null : customerId,
                string.IsNullOrWhiteSpace(status) ? null : status, ct, demo);
        }
        catch (RuleException e)
        {
            TempData["Error"] = e.Message;
            return RedirectToAction(nameof(Index));
        }

        if (format is "pdf" or "xlsx")
        {
            var title = report.Kind;
            var period = $"{report.From:dd MMM yyyy} – {report.To:dd MMM yyyy}";
            var headers = new[] { "Date", "Reference", "Customer / responsible", "Status", "Litres",
                "Net sales USD", "Net receipts USD", "Balance / remaining", "Recorded cost USD" };
            var rows = report.Rows
                .Select(row => new object[] { row.Date, row.Reference, row.Customer, row.Status, row.Litres,
                    row.Sales, row.Payments, row.Balance, row.EstimatedCost })
                .ToArray();
            var note = report.Kind == "Inventory"
                ? "Current stock snapshot; balance column shows reserved litres. Date filters apply to transaction reports."
                : "Amounts reflect recorded transactions. Profit estimate is net sales less recorded fuel cost; "
                    + "it excludes salaries, transport and other overhead. Up to 10,000 records per export.";

            if (report.DemandPlan is { } plan)
            {
                title = plan.IsDemo ? "Demand forecast (demo data)" : report.Kind;
                period = $"{plan.FirstPlanningMonth:MMM yyyy} – {plan.FirstPlanningMonth.AddMonths(2):MMM yyyy}";
                headers = ["Month", "Forecast demand (L)", "Available stock (L)", "Projected shortfall (L)"];
                rows = plan.PlanningMonths.Select(month => new object[]
                    { month.Month.ToString("MMM yyyy"), month.Litres, plan.AvailableLitres, plan.ShortfallFor(month) })
                    .ToArray();
                note = $"{plan.Forecast.Source}. {plan.Forecast.Note} {DemandPlan.StockBasis}";
            }

            if (format == "pdf")
                return File(pdf.Report(title, period, headers, rows, note), "application/pdf", "dieselflow-report.pdf");
            return File(BusinessSpreadsheet.Export(title, headers, rows, note),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "dieselflow-report.xlsx");
        }

        if (report.DemandPlan is null)
            ViewBag.Customers = await Db.Set<Customer>().AsNoTracking().OrderBy(customer => customer.Name).ToListAsync(ct);
        return View(report);
    }
}

using GenPower.Admin.Reporting;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager,Staff")]
[Area("Management")]
public sealed class ReportsController(ReportService reports, IAdminRepository repo, BusinessDocumentRenderer pdf) : OperationController
{
    public async Task<IActionResult> Index(string? period, string? generatorId, CancellationToken ct)
    {
        period ??= DateTime.UtcNow.ToString("yyyy-MM");
        ViewBag.Generators = await repo.GeneratorsAsync(ct);
        try
        {
            return View(await reports.GetAsync(period, generatorId, ct));
        }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; return RedirectToAction("Index", "Dashboard"); }
    }
    public async Task<IActionResult> Export(string period, string? generatorId, CancellationToken ct)
    {
        try
        {
            return File(ExcelReportExporter.Export(await reports.GetAsync(period, generatorId, ct)), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"genpower-report-{period}.xlsx");
        }
        catch (BusinessRuleException ex) { return BadRequest(ex.Message); }
    }

    [HttpGet]
    public async Task<IActionResult> ExportPdf(string period, string? generatorId, CancellationToken ct)
    {
        try
        {
            var report = await reports.GetAsync(period, generatorId, ct);
            var rows = report.Rows.Select(row => new object[]
            {
                row.Generator, row.Billed, row.Collected, row.Outstanding, row.AllocatedAmps, row.CapacityAmps
            }).ToList();
            if (rows.Count == 0) rows.Add(["No generators match the filters", "", "", "", "", ""]);
            rows.Add(["Total", report.Billed, report.Collected, report.Outstanding,
                report.Rows.Sum(row => row.AllocatedAmps), report.Rows.Sum(row => row.CapacityAmps)]);
            var scope = report.GeneratorId is null ? "All accessible generators" : report.Rows.FirstOrDefault()?.Generator ?? "Selected generator";
            var bytes = pdf.Report("Billing & collections", $"{report.Period} | {scope}",
                ["Generator", $"Billed ({report.Currency})", $"Collected ({report.Currency})", $"Outstanding ({report.Currency})", "Allocated (A)", "Capacity (A)"],
                rows.ToArray(), "Collections use successful payment dates in Beirut and can include invoices from earlier months. Capacity reflects the current allocation.",
                brand: "GenPower");
            return File(bytes, "application/pdf", $"genpower-report-{report.Period}.pdf");
        }
        catch (BusinessRuleException ex) { return BadRequest(ex.Message); }
    }
}

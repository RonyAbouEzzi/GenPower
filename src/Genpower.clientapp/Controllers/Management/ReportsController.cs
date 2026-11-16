using GenPower.Admin.Reporting;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager,Staff")]
[Area("Management")]
public sealed class ReportsController(ReportService reports, IAdminRepository repo) : OperationController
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
}

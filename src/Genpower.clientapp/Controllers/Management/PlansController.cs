using GenPower.Admin.Data;
using GenPower.Admin.Security;
using Microsoft.EntityFrameworkCore;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager")]
[Area("Management")]
public sealed class PlansController(IAdminRepository repo, CatalogueService service, AdminDbContext db) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await repo.PlansAsync(ct));
    [HttpGet]
    public async Task<IActionResult> Edit(string? id, CancellationToken ct)
    {
        await Populate(ct);
        if (id is null)
            return View(new PlanViewModel());
        var r = (await repo.PlansAsync(ct)).SingleOrDefault(x => x.Id == id);
        return r is null ? NotFound() : View(new PlanViewModel { Id = r.Id, ManagerId = r.ManagerId, Name = r.Name, ImageUrl = r.ImageUrl, Version = r.Version, Maintenance = r.Maintenance, BillingType = r.BillingType, Amps = r.Amps, PricePerKwh = r.PricePerKwh, FixedMonthlyAmount = r.FixedMonthlyAmount, IsActive = r.IsActive });
    }
    [HttpPost]
    public async Task<IActionResult> Edit(PlanViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await ExecuteAsync(() => service.SavePlanAsync(model, ActorId, ct)))
        {
            await Populate(ct);
            return View(model);
        }
        TempData["Success"] = "Plan saved.";
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        if (await ExecuteAsync(() => service.DeletePlanAsync(id, ActorId, ct)))
            TempData["Success"] = "Plan deleted.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Index));
    }
    private async Task Populate(CancellationToken ct)
    {
        ViewBag.Managers = User.IsInRole("Admin") ? await OwnerOptions.ManagersAsync(db, ct) : [];
        ViewBag.Areas = await db.Areas.Where(a => a.IsActive).OrderBy(a => a.Name).ToListAsync(ct);
    }

}

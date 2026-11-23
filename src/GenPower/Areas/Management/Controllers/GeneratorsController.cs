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
public sealed class GeneratorsController(IAdminRepository repo, CatalogueService service, AdminDbContext db) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await repo.GeneratorsAsync(ct));
    [HttpGet]
    public async Task<IActionResult> Edit(string? id, CancellationToken ct)
    {
        await Populate(ct);
        if (id is null)
            return View(new GeneratorViewModel { ManagerId = db.CurrentManagerId });
        var r = (await repo.GeneratorsAsync(ct)).SingleOrDefault(x => x.Id == id);
        return r is null ? NotFound() : View(new GeneratorViewModel
        {
            Id = r.Id, ManagerId = r.ManagerId, Name = r.Name, Location = r.Location, CapacityAmps = r.CapacityAmps,
            IsActive = r.IsActive, Version = r.Version,
            TankLitres = r.TankLitres, FuelLitres = r.FuelLitres, BurnLitresPerHour = r.BurnLitresPerHour,
            AreaIds = await db.GeneratorCoverages.Where(c => c.GeneratorId == r.Id).Select(c => c.AreaId).ToListAsync(ct)
        });
    }
    [HttpPost]
    public async Task<IActionResult> Edit(GeneratorViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await ExecuteAsync(() => service.SaveGeneratorAsync(model, ActorId, ct)))
        {
            await Populate(ct);
            return View(model);
        }
        TempData["Success"] = "Generator saved.";
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    public async Task<IActionResult> SetFuelTracking(string id, long version, bool start, CancellationToken ct)
    {
        if (ModelState.IsValid && await ExecuteAsync(() => service.SetFuelTrackingAsync(id, version, start, ActorId, ct)))
            TempData["Success"] = start ? "Diesel runtime tracking started." : "Diesel runtime tracking paused.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        if (await ExecuteAsync(() => service.DeleteGeneratorAsync(id, ActorId, ct)))
            TempData["Success"] = "Generator deleted.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Index));
    }
    private async Task Populate(CancellationToken ct)
    {
        ViewBag.Managers = User.IsInRole("Admin") ? await OwnerOptions.ManagersAsync(db, ct) : [];
        ViewBag.Areas = await db.Areas.Where(a => a.IsActive && a.ManagerId != null && a.Latitude != null && a.Longitude != null && a.RadiusMeters != null).OrderBy(a => a.Name).ToListAsync(ct);
    }

}

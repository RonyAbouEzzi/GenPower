using GenPower.Admin.Data;
using GenPower.Admin.Security;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager")]
[Area("Management")]
public sealed class AreasController(AreaService service, AdminDbContext db) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        await Populate(ct);
        return View(await service.ListAsync(ct));
    }
    [HttpGet]
    public async Task<IActionResult> Edit(string? id, CancellationToken ct)
    {
        await Populate(ct);
        if (id is null)
            return View(new AreaForm());
        var area = await service.FindAsync(id, ct);
        return area is null ? NotFound() : View(new AreaForm { Id = area.Id, ManagerId = area.ManagerId, Name = area.Name, Latitude = area.Latitude, Longitude = area.Longitude, RadiusMeters = area.RadiusMeters ?? 500, IsActive = area.IsActive, Version = area.Version });
    }
    [HttpPost]
    public async Task<IActionResult> Edit(AreaForm model, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await ExecuteAsync(() => service.SaveAsync(model, ActorId, ct)))
        {
            await Populate(ct);
            return View(model);
        }
        TempData["Success"] = "Service area saved.";
        return RedirectToAction(nameof(Index));
    }
    private async Task Populate(CancellationToken ct) => ViewBag.Managers = User.IsInRole("Admin") ? await OwnerOptions.ManagersAsync(db, ct) : [];
}

using GenPower.Admin.Data;
using GenPower.Admin.Security;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using GenPower.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager")]
[Area("Management")]
public sealed class PlansController(IAdminRepository repo, CatalogueService service, AdminDbContext db, PlanImageStorage images) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await repo.PlansAsync(ct));
    [HttpGet]
    public async Task<IActionResult> Edit(string? id, CancellationToken ct)
    {
        await Populate(ct);
        if (id is null)
            return View(new PlanViewModel());
        var r = (await repo.PlansAsync(ct)).SingleOrDefault(x => x.Id == id);
        return r is null ? NotFound() : View(new PlanViewModel { Id = r.Id, GeneratorId = r.GeneratorId, Name = r.Name, ImageUrl = PlanImageUrls.IsStored(r.ImageUrl) ? null : r.ImageUrl, ExistingImageUrl = r.ImageUrl, Version = r.Version, Maintenance = r.Maintenance, BillingType = r.BillingType, Amps = r.Amps, PricePerKwh = r.PricePerKwh, FixedMonthlyAmount = r.FixedMonthlyAmount, IsActive = r.IsActive });
    }
    [HttpPost, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Edit(PlanViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await ExecuteAsync(async () =>
            {
                var file = model.ImageUpload ?? model.CameraPhoto;
                var uploadedUrl = file is null ? null : await images.SaveAsync(file, ct);
                try { await service.SavePlanAsync(model, ActorId, ct, uploadedUrl); }
                catch (BusinessRuleException) when (uploadedUrl is not null)
                {
                    var path = images.Resolve(uploadedUrl[PlanImageUrls.UploadPrefix.Length..]);
                    if (path is not null) System.IO.File.Delete(path);
                    throw;
                }
            }))
        {
            await Populate(ct);
            if (model.Id is not null)
                model.ExistingImageUrl = (await repo.PlansAsync(ct)).SingleOrDefault(p => p.Id == model.Id)?.ImageUrl;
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
        var owners = User.IsInRole("Admin")
            ? (await OwnerOptions.ManagersAsync(db, ct)).ToDictionary(m => m.Value, m => m.Text)
            : new Dictionary<string, string>();
        ViewBag.Generators = (await repo.GeneratorsAsync(ct))
            .Where(g => g.ManagerId is not null)
            .Select(g =>
            {
                var location = $"{g.Name} · {g.Location}";
                var label = owners.TryGetValue(g.ManagerId!, out var owner) ? $"{location} · {owner}" : location;
                if (!g.IsActive) label += " (inactive)";
                return new SelectListItem(label, g.Id);
            }).ToList();
    }

}

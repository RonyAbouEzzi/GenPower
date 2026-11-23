using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class ProfileController(IClientRepository repo, ResidentService service) : OperationController
{
    [HttpGet]
    public async Task<IActionResult> Edit(CancellationToken ct)
    {

        var p = await repo.ProfileAsync(ActorId, ct);
        return p is null ? NotFound() : View(new ProfileViewModel { Latitude = p.Latitude, Longitude = p.Longitude, LocationLocked = await repo.LocationLockedAsync(ActorId, ct), FullName = p.FullName, Phone = p.Phone, Address = p.Address, Version = p.Version });
    }
    [HttpPost]
    public async Task<IActionResult> Edit(ProfileViewModel model, CancellationToken ct)
    {
        model.LocationLocked = await repo.LocationLockedAsync(ActorId, ct);
        if (!ModelState.IsValid || !await ExecuteAsync(() => service.UpdateProfileAsync(ActorId, model, ct)))
            return View(model);
        TempData["Success"] = "Profile saved. Staff will receive the update.";
        return RedirectToAction("Index", "Dashboard");
    }
}

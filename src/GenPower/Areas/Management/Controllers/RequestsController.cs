using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager")]
[Area("Management")]
public sealed class RequestsController(IAdminRepository repo, SubscriptionService service) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Plans = await repo.PlansAsync(ct);
        ViewBag.Subscriptions = await repo.SubscriptionsAsync(ct);
        ViewBag.Customers = await repo.CustomersAsync(ct);
        ViewBag.Generators = (await repo.GeneratorsAsync(ct)).Where(g => g.IsActive).ToList();
        return View(await repo.RequestsAsync(ct));
    }
    [HttpPost]
    public async Task<IActionResult> Decide(DecisionViewModel model, CancellationToken ct)
    {
        string? result = null;
        if (ModelState.IsValid && await ExecuteAsync(async () => result = await service.DecideAsync(model, ActorId, ct)))
            TempData["Success"] = $"Request {result?.ToLowerInvariant()}.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Index));
    }
}

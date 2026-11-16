using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager")]
[Area("Management")]
public sealed class SubscriptionsController(IAdminRepository repo, SubscriptionService service) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await repo.SubscriptionsAsync(ct));
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var m = new AssignmentViewModel();
        await Populate(m, ct);
        return View(m);
    }
    [HttpPost]
    public async Task<IActionResult> Create(AssignmentViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await ExecuteAsync(() => service.AssignAsync(model, ActorId, ct)))
        {
            await Populate(model, ct);
            return View(model);
        }
        TempData["Success"] = "Subscription assigned. The resident will receive it automatically.";
        return RedirectToAction(nameof(Index));
    }
    private async Task Populate(AssignmentViewModel m, CancellationToken ct)
    {
        var assigned = (await repo.SubscriptionsAsync(ct)).Select(x => x.CustomerId).ToHashSet();
        m.Customers = (await repo.CustomersAsync(ct)).Where(x => !assigned.Contains(x.Id)).ToList();
        m.Generators = (await repo.GeneratorsAsync(ct)).Where(x => x.IsActive).ToList();
        m.Plans = (await repo.PlansAsync(ct)).Where(x => x.IsActive).ToList();
    }
}

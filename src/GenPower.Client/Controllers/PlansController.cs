using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class PlansController(IClientRepository repo, PlanCatalogueService catalogue) : OperationController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? billingType, string? requestId, CancellationToken ct)
    {
        if (requestId is not null)
        {
            var draft = await repo.RequestAsync(requestId, ActorId, ct);
            if (draft is null)
                return NotFound();
            if (draft.Status != "Draft")
            {
                TempData["Error"] = "Only a draft can have its plan changed.";
                return RedirectToAction("Index", "Requests");
            }
        }
        var model = new PlanCatalogueViewModel();
        await ExecuteAsync(async () => model = await catalogue.GetAsync(ActorId, billingType, ct));
        model.DraftId = requestId;
        return View(model);
    }
}

using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class RequestsController(IClientRepository repo, ResidentService service) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var subscription = await repo.SubscriptionAsync(ActorId, ct);
        return View(new RequestListViewModel(await repo.RequestsAsync(ActorId, ct), await repo.PlanNamesAsync(ct), subscription?.Status == "Active", subscription));
    }
    [HttpGet]
    public async Task<IActionResult> Edit(string? id, CancellationToken ct, string? billingType = null, string? generatorId = null)
    {
        var model = new RequestViewModel { BillingType = billingType ?? "", GeneratorId = generatorId ?? "" };
        if (id is not null)
        {
            var r = await repo.RequestAsync(id, ActorId, ct);
            if (r is null)
                return NotFound();
            if (r.Status != "Draft")
                return BadRequest("Only drafts can be edited.");
            model.Id = r.Id;
            model.RequestedPlanId = r.RequestedPlanId;
            model.Reason = r.Reason;
            model.GeneratorId = generatorId ?? r.GeneratorId ?? "";
        }
        await Populate(model, ct);
        return View(model);
    }
    [HttpPost]
    public async Task<IActionResult> Edit(RequestViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid || !await ExecuteAsync(() => service.SaveDraftAsync(ActorId, model, ct)))
        {
            await Populate(model, ct);
            return View(model);
        }
        TempData["Success"] = "Draft saved. Submit it when you are ready.";
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    public async Task<IActionResult> Submit(string id, CancellationToken ct)
    {
        if (await ExecuteAsync(() => service.SubmitAsync(ActorId, id, ct)))
            TempData["Success"] = "Request submitted. Awaiting the manager's decision.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Index));
    }
    [HttpPost]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        if (await ExecuteAsync(() => service.DeleteDraftAsync(ActorId, id, ct)))
            TempData["Success"] = "Draft deleted.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> Cancel(CancellationToken ct)
    {
        var subscription = await repo.SubscriptionAsync(ActorId, ct);
        if (subscription?.Status != "Active")
            return RedirectToAction(nameof(Index));
        return View(new CancelPlanViewModel { Subscription = subscription, SubscriptionId = subscription.Id, Version = subscription.Version });
    }
    [HttpPost]
    public async Task<IActionResult> Cancel(CancelPlanViewModel model, CancellationToken ct)
    {
        model.Subscription = await repo.SubscriptionAsync(ActorId, ct);
        if (!ModelState.IsValid || !await ExecuteAsync(() => service.RequestCancellationAsync(ActorId, model, ct)))
            return View(model);
        TempData["Success"] = "Cancellation submitted. Your current plan stays active until Admin approves it.";
        return RedirectToAction(nameof(Index));
    }
    private async Task Populate(RequestViewModel model, CancellationToken ct)
    {
        var s = await repo.SubscriptionAsync(ActorId, ct);
        model.HasSubscription = s?.Status == "Active";
        model.CurrentPlanName = model.HasSubscription ? s?.PlanName : null;
        var profile = await repo.ProfileAsync(ActorId, ct);
        model.AreaName = GenPower.Contracts.Geography.ValidPoint(profile?.Latitude, profile?.Longitude) ? FormattableString.Invariant($"{profile!.Latitude:F6}, {profile.Longitude:F6}") : null;
        model.AvailableGenerators = await repo.GeneratorsAsync(profile?.Latitude, profile?.Longitude, ct);
        if (model.HasSubscription)
            model.GeneratorId = s!.GeneratorId;
        else if (!model.AvailableGenerators.Any(g => g.Id == model.GeneratorId))
            model.GeneratorId = model.AvailableGenerators.FirstOrDefault()?.Id ?? "";
        var generator = model.AvailableGenerators.SingleOrDefault(g => g.Id == model.GeneratorId);
        var plans = (await repo.PlansAsync(ct)).Where(p => generator?.ManagerId is not null && p.ManagerId == generator.ManagerId).ToList();
        model.BillingType = model.BillingType is "Metered" or "Fixed" ? model.BillingType
            : plans.FirstOrDefault(p => p.Id == model.RequestedPlanId)?.BillingType ?? s?.BillingType ?? "Metered";
        model.AvailablePlans = plans.Where(p => p.BillingType == model.BillingType && (!model.HasSubscription || p.Id != s?.PlanId)).ToList();
    }
}

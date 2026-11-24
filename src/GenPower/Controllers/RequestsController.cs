using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using GenPower.Client.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class RequestsController(IClientRepository repo, ResidentService service, PlanCatalogueService catalogue) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct, string? q = null, int page = 1)
    {
        var subscription = await repo.SubscriptionAsync(ActorId, ct);
        var currentPlan = subscription is null ? null : await repo.PlanAsync(subscription.PlanId, ct);
        var planNames = await repo.PlanNamesAsync(ct);
        var term = ListSearch.Normalize(q);
        var matchingPlans = term.Length == 0 ? [] : planNames.Where(plan => ListSearch.Matches(term, plan.Value)).Select(plan => plan.Key).ToArray();
        var (listing, awaiting) = await repo.RequestsPageAsync(ActorId, term, matchingPlans, page, ct);
        ViewData["ListSearch"] = term;
        return View(new RequestListViewModel(listing, planNames, awaiting, subscription, currentPlan));
    }
    [HttpGet]
    public async Task<IActionResult> Edit(string? id, CancellationToken ct, string? billingType = null, string? generatorId = null, string? planId = null)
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
        if (planId is not null)
            model.RequestedPlanId = planId;
        if (string.IsNullOrWhiteSpace(model.RequestedPlanId))
            return RedirectToAction("Index", "Plans", new
            {
                billingType,
                requestId = id
            });
        await Populate(model, ct);
        if (model.SelectedOffer is not { CanChoose: true })
        {
            TempData["Error"] = model.AwaitingApproval ? "Wait for the current request's decision before choosing another plan."
                : "This plan is no longer available for your connection. Choose an available plan below.";
            return RedirectToAction("Index", "Plans", new
            {
                billingType,
                requestId = id
            });
        }
        model.BillingType = model.SelectedOffer.Plan.BillingType;
        return View(model);
    }
    [HttpPost]
    public async Task<IActionResult> Edit(RequestViewModel model, CancellationToken ct, string intent = "draft")
    {
        await Populate(model, ct);
        if (intent is not ("draft" or "submit"))
            ModelState.AddModelError("", "Choose Save draft or Submit for approval.");
        if (model.SelectedOffer is not { CanChoose: true })
            ModelState.AddModelError("", model.AwaitingApproval ? "Wait for the current request's decision before choosing another plan."
                : "This plan is no longer available for your connection. Choose another available plan.");
        if (!ModelState.IsValid || !await ExecuteAsync(() => intent == "submit" ? service.SaveAndSubmitAsync(ActorId, model, ct) : service.SaveDraftAsync(ActorId, model, ct)))
        {
            return View(model);
        }
        TempData["Success"] = intent == "submit" ? "Request submitted. Awaiting the manager's decision." : "Draft saved. Submit it when you are ready.";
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
        var options = await catalogue.GetAsync(ActorId, "All", ct);
        model.HasSubscription = options.Subscription?.Status == "Active";
        model.CurrentPlanName = model.HasSubscription ? options.Subscription?.PlanName : null;
        model.AreaName = options.HasLocation ? options.LocationLabel : null;
        model.AwaitingApproval = options.AwaitingApproval;
        model.AvailableGenerators = options.Groups.Select(g => g.Generator).ToList();
        model.AvailablePlans = options.Groups.SelectMany(g => g.Offers).Select(o => o.Plan).DistinctBy(p => p.Id).ToList();
        model.SelectedOffer = options.Groups.SelectMany(g => g.Offers).SingleOrDefault(o =>
            o.Plan.Id == model.RequestedPlanId && o.Generator.Id == model.GeneratorId);
    }
}

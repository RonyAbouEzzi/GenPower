using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using GenPower.Client.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager,Staff")]
[Area("Management")]
public sealed class SubscriptionsController(IAdminRepository repo, SubscriptionService service) : OperationController
{
    public async Task<IActionResult> Index(string? q, string? selected, CancellationToken ct, int page = 1)
    {
        var term = ListSearch.Normalize(q);
        var records = repo.SubscriptionRecords();
        var counts = await records.GroupBy(_ => 1).Select(group => new SubscriberCounts(
            group.Count(), group.Count(s => s.Status == "Active"), group.Count(s => s.BillingType == "Metered"),
            group.Count(s => s.BillingType == "Fixed"))).SingleOrDefaultAsync(ct);
        if (term.Length != 0)
            records = records.Where(s => s.Customer.FullName.Contains(term) || s.Customer.Email.Contains(term) ||
                s.Customer.Phone.Contains(term) || s.Customer.Address.Contains(term) || s.Plan.Name.Contains(term) ||
                s.Generator.Name.Contains(term) || s.Status.Contains(term) || s.Meter != null && s.Meter.MeterNumber.Contains(term));
        var listing = await PageResult<GenPower.Admin.Models.Entities.Subscription>.ReadAsync(
            records.OrderBy(s => s.Customer.FullName).ThenBy(s => s.Id), page, ct);
        var current = selected is null ? null : listing.Items.Find(s => s.Id == selected) ?? await records.SingleOrDefaultAsync(s => s.Id == selected, ct);
        ViewData["ListSearch"] = term;
        return View(new SubscriberListViewModel(listing, counts ?? new(0, 0, 0, 0), current ?? listing.Items.FirstOrDefault()));
    }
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
        var generatorIds = m.Generators.Select(g => g.Id).ToHashSet();
        m.Plans = (await repo.PlansAsync(ct)).Where(p => p.IsActive && p.GeneratorId is { } id && generatorIds.Contains(id)).ToList();
    }
}

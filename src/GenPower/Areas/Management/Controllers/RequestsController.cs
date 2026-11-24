using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using GenPower.Admin.Models.Entities;
using GenPower.Client.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager,Staff")]
[Area("Management")]
public sealed class RequestsController(IAdminRepository repo, SubscriptionService service) : OperationController
{
    public async Task<IActionResult> Index(string? q, CancellationToken ct, int page = 1)
    {
        var term = ListSearch.Normalize(q);
        var plans = await repo.PlansAsync(ct);
        var records = repo.RequestRecords();
        List<Customer> customers = term.Length == 0 ? [] : await repo.CustomersAsync(ct);
        if (term.Length != 0)
        {
            var planIds = plans.Where(p => ListSearch.Matches(term, p.Name)).Select(p => p.Id).ToArray();
            var customerIds = customers.Where(c => ListSearch.Matches(term, c.FullName)).Select(c => c.Id).ToArray();
            records = records.Where(r => r.CustomerName != null && r.CustomerName.Contains(term) || customerIds.Contains(r.CustomerId) ||
                planIds.Contains(r.RequestedPlanId) || r.Status.Contains(term) || r.Action.Contains(term));
        }
        var listing = await PageResult<PlanChangeRequest>.ReadAsync(records.OrderBy(r => r.Status != "Pending")
            .ThenByDescending(r => r.SubmittedAt).ThenBy(r => r.Id), page, ct);
        var listedCustomers = listing.Items.Select(r => r.CustomerId).Distinct().ToArray();
        ViewBag.Plans = plans;
        ViewBag.Subscriptions = await repo.SubscriptionRecords().Where(s => listedCustomers.Contains(s.CustomerId)).ToListAsync(ct);
        ViewBag.Customers = term.Length == 0 && listing.Items.Any(r => r.CustomerName is null) ? await repo.CustomersAsync(ct) : customers;
        ViewBag.Generators = (await repo.GeneratorsAsync(ct)).Where(g => g.IsActive).ToList();
        ViewData["ListSearch"] = term;
        return View(listing);
    }
    [HttpPost]
    public async Task<IActionResult> Decide(DecisionViewModel model, string? q, CancellationToken ct, int page = 1)
    {
        string? result = null;
        if (ModelState.IsValid && await ExecuteAsync(async () => result = await service.DecideAsync(model, ActorId, ct)))
            TempData["Success"] = $"Request {result?.ToLowerInvariant()}.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Index), new { page, q });
    }
}

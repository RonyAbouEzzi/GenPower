using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize(Roles = "Admin,Manager,Staff")]
[Area("Management")]
public sealed class InvoicesController(IAdminRepository repo, InvoiceService service, MonthlyPricingService pricing, InvoiceDocumentService documents, GenPower.Documents.InvoicePdfRenderer pdf) : OperationController
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Download(string id, CancellationToken ct)
    {
        var invoice = (await repo.InvoicesAsync(ct)).SingleOrDefault(x => x.Id == id);
        if (invoice is null) return NotFound();
        var document = await documents.CreateAsync(invoice, ct);
        return File(pdf.Render(document), "application/pdf", document.FileName);
    }
    [HttpGet]
    public async Task<IActionResult> Index(InvoiceFilterViewModel model, CancellationToken ct)
    {
        model.Customers = (await repo.SubscriptionsAsync(ct)).Select(s => s.Customer).DistinctBy(c => c.Id).ToList();
        if (ModelState.IsValid && await ExecuteAsync(() => { BillingRules.ValidatePeriod(model.Period); return Task.CompletedTask; }))
            model.Invoices = (await repo.InvoicesAsync(ct)).Where(i => i.Period == model.Period
                && (model.BillingType == "All" || i.BillingType == model.BillingType)
                && (string.IsNullOrWhiteSpace(model.CustomerId) || i.CustomerId == model.CustomerId)).ToList();
        return View(model);
    }
    [HttpPost]
    public async Task<IActionResult> Generate(InvoiceFilterViewModel model, CancellationToken ct)
    {
        InvoiceBatchResult? result = null;
        if (ModelState.IsValid && await ExecuteAsync(async () => result = await service.GenerateAsync(model, ActorId, ct)))
            TempData["Success"] = result!.Summary;
        else
            FlashErrors();
        return RedirectToAction(nameof(Index), new
        {
            model.Period,
            model.BillingType,
            model.CustomerId
        });
    }
    [HttpGet, Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Prices(string? period, CancellationToken ct)
    {
        MonthlyPricesViewModel? model = null;
        if (await ExecuteAsync(async () => model = await pricing.ReadAsync(period ?? BillingRules.CurrentPeriod, ct)))
            return View(model);
        FlashErrors();
        return RedirectToAction(nameof(Index));
    }
    [HttpPost, Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Price(MonthlyPriceEditViewModel model, CancellationToken ct)
    {
        if (ModelState.IsValid && await ExecuteAsync(() => pricing.SaveAsync(model, ActorId, ct)))
            TempData["Success"] = "Current prices and Maintenance saved. Issued invoices and reports keep their recorded amounts.";
        else
            FlashErrors();
        return RedirectToAction(nameof(Prices), new
        {
            model.Period
        });
    }
    public async Task<IActionResult> Details(string id, CancellationToken ct)
    {
        var invoice = (await repo.InvoicesAsync(ct)).SingleOrDefault(x => x.Id == id);
        return invoice is null ? NotFound() : View(await documents.CreateAsync(invoice, ct));
    }
    [HttpGet] public async Task<IActionResult> Create(CancellationToken ct) => View(new IssueInvoiceViewModel { Subscriptions = await repo.SubscriptionsAsync(ct) });
    [HttpPost]
    public async Task<IActionResult> Create(IssueInvoiceViewModel model, CancellationToken ct)
    {
        string? id = null;
        if (!ModelState.IsValid || !await ExecuteAsync(async () => id = await service.IssueAsync(model, ActorId, ct)))
        {
            model.Subscriptions = await repo.SubscriptionsAsync(ct);
            return View(model);
        }
        TempData["Success"] = "Invoice issued and queued for the resident.";
        return RedirectToAction(nameof(Details), new
        {
            id
        });
    }
}

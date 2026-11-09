using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class InvoicesController(IClientRepository repo, ResidentService service) : OperationController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await repo.InvoicesAsync(ActorId, ct));
    public async Task<IActionResult> Details(string id, CancellationToken ct)
    {
        var invoice = await repo.InvoiceAsync(id, ActorId, ct);
        if (invoice is null) return NotFound();
        ViewBag.SuccessfulPayment = (await repo.PaymentsAsync(ActorId, ct)).SingleOrDefault(p => p.InvoiceId == id && p.Outcome == "Succeeded");
        return View(invoice);
    }
    [HttpGet]
    public async Task<IActionResult> Pay(string id, CancellationToken ct)
    {
        var invoice = await repo.InvoiceAsync(id, ActorId, ct);
        if (invoice is null) return NotFound();
        if (invoice.Status == "Paid" || invoice.Total <= invoice.PaidAmount) return RedirectToAction(nameof(Details), new { id });
        var successful = (await repo.PaymentsAsync(ActorId, ct)).SingleOrDefault(p => p.InvoiceId == id && p.Outcome == "Succeeded");
        if (successful is not null) return RedirectToAction(nameof(Receipt), new { id = successful.Id });
        return View(new CheckoutViewModel { InvoiceId = invoice.Id, Invoice = invoice });
    }
    [HttpPost]
    public async Task<IActionResult> Pay(CheckoutViewModel model, CancellationToken ct)
    {
        model.Invoice = await repo.InvoiceAsync(model.InvoiceId, ActorId, ct);
        if (model.Invoice is null) return NotFound();
        if (!ModelState.IsValid) return View(model);
        GenPower.Client.Models.Entities.PaymentAttempt? payment = null;
        if (!await ExecuteAsync(async () => payment = await service.PayAsync(ActorId, model, ct))) return View(model);
        return RedirectToAction(nameof(Receipt), new { id = payment!.Id });
    }
    public async Task<IActionResult> Receipt(string id, CancellationToken ct)
    {
        var payment = (await repo.PaymentsAsync(ActorId, ct)).SingleOrDefault(p => p.Id == id);
        if (payment is null) return NotFound();
        var invoice = await repo.InvoiceAsync(payment.InvoiceId, ActorId, ct);
        return invoice is null ? NotFound() : View(new PaymentReceiptViewModel(payment, invoice));
    }
    public async Task<IActionResult> Payments(CancellationToken ct) => View(await repo.PaymentsAsync(ActorId, ct));
}

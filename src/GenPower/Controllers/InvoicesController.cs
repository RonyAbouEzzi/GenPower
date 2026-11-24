using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.ViewModels;
using GenPower.Client.Infrastructure;
using GenPower.Client.Models.Entities;
using GenPower.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize(Roles = "Customer")]
public sealed class InvoicesController(IClientRepository repo, CardCheckoutService service, InvoiceDocumentService documents, GenPower.Documents.InvoicePdfRenderer pdf) : OperationController
{
    public async Task<IActionResult> Index(string? q, CancellationToken ct, int page = 1)
    {
        var term = ListSearch.Normalize(q);
        var records = repo.InvoiceRecords(ActorId);
        if (term.Length != 0)
            records = records.Where(i => i.Period.Contains(term) || i.PlanName.Contains(term) || i.Status.Contains(term) ||
                i.BillingType.Contains(term) || i.Id.Contains(term));
        ViewData["ListSearch"] = term;
        return View(await PageResult<InvoiceCopy>.ReadAsync(records.OrderByDescending(i => i.Period).ThenBy(i => i.Id), page, ct));
    }
    public async Task<IActionResult> Details(string id, CancellationToken ct)
    {
        var invoice = await repo.InvoiceAsync(id, ActorId, ct);
        if (invoice is null)
            return NotFound();
        ViewBag.SuccessfulPayment = (await repo.PaymentsAsync(ActorId, ct)).SingleOrDefault(p => p.InvoiceId == id && p.Outcome == "Succeeded");
        return View(await documents.CreateAsync(invoice, ct));
    }
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Download(string id, CancellationToken ct)
    {
        var invoice = await repo.InvoiceAsync(id, ActorId, ct);
        if (invoice is null) return NotFound();
        var document = await documents.CreateAsync(invoice, ct);
        return File(pdf.Render(document), "application/pdf", document.FileName);
    }
    [HttpGet]
    public async Task<IActionResult> Pay(string id, CancellationToken ct)
    {
        var invoice = await repo.InvoiceAsync(id, ActorId, ct);
        if (invoice is null)
            return NotFound();
        if (invoice.Status == "Paid" || invoice.Total <= invoice.PaidAmount)
            return RedirectToAction(nameof(Details), new
            {
                id
            });
        var successful = (await repo.PaymentsAsync(ActorId, ct)).SingleOrDefault(p => p.InvoiceId == id && p.Outcome == "Succeeded");
        if (successful is not null)
            return RedirectToAction(nameof(Receipt), new
            {
                id = successful.Id
            });
        return View(new CheckoutViewModel { InvoiceId = invoice.Id, Invoice = invoice, Configured = service.Configured });
    }
    [HttpPost]
    public async Task<IActionResult> Pay(CheckoutViewModel model, CancellationToken ct)
    {
        model.Invoice = await repo.InvoiceAsync(model.InvoiceId, ActorId, ct);
        if (model.Invoice is null)
            return NotFound();
        if (!ModelState.IsValid)
            return View(model);
        model.Configured = service.Configured;
        GenPower.Client.Models.Entities.CardCheckout? checkout = null;
        if (!await ExecuteAsync(async () => checkout = await service.StartAsync(ActorId, model.InvoiceId, ct)))
            return View(model);
        return checkout!.Status == "Paid" ? RedirectToAction(nameof(Receipt), new
        {
            id = checkout.Id
        }) : Redirect(checkout.CheckoutUrl!);
    }
    [HttpGet]
    public async Task<IActionResult> Complete(string id, string sessionId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(sessionId) || id.Length > 36 || sessionId.Length > 255)
        {
            TempData["Error"] = "The checkout reference is missing or invalid.";
            return RedirectToAction(nameof(Index));
        }
        GenPower.Client.Models.Entities.CardCheckout? checkout = null;
        if (!await ExecuteAsync(async () => checkout = await service.RefreshAsync(id, sessionId, ActorId, ct)))
        {
            FlashErrors();
            return RedirectToAction(nameof(Index));
        }
        if (checkout!.Status == "Paid")
            return RedirectToAction(nameof(Receipt), new
            {
                id = checkout.Id
            });
        TempData["Error"] = "Stripe has not confirmed this payment yet. Your invoice has not been marked paid. You can reopen checkout or check again later.";
        return RedirectToAction(nameof(Details), new
        {
            id = checkout.InvoiceId
        });
    }
    [HttpGet]
    public IActionResult CancelCheckout(string id)
    {
        TempData["Error"] = "Checkout was closed. Closing this page does not confirm a payment. Check your invoice before trying again.";
        return RedirectToAction(nameof(Index));
    }
    public async Task<IActionResult> Receipt(string id, CancellationToken ct)
    {
        var payment = (await repo.PaymentsAsync(ActorId, ct)).SingleOrDefault(p => p.Id == id);
        if (payment is null)
            return NotFound();
        var invoice = await repo.InvoiceAsync(payment.InvoiceId, ActorId, ct);
        return invoice is null ? NotFound() : View(new PaymentReceiptViewModel(payment, invoice));
    }
    public async Task<IActionResult> Payments(string? q, CancellationToken ct, int page = 1)
    {
        var term = ListSearch.Normalize(q);
        var records = repo.PaymentRecords(ActorId);
        if (term.Length != 0)
        {
            var cash = ListSearch.Matches(term, InvoicePaymentMethods.Cash);
            var online = ListSearch.Matches(term, InvoicePaymentMethods.Online);
            var cashPrefix = InvoicePaymentMethods.CashReference("");
            records = records.Where(p => p.TransactionId.Contains(term) || p.Outcome.Contains(term) ||
                cash && p.TransactionId.StartsWith(cashPrefix) || online && !p.TransactionId.StartsWith(cashPrefix));
        }
        ViewData["ListSearch"] = term;
        return View(await PageResult<PaymentAttempt>.ReadAsync(records.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id), page, ct));
    }
}
